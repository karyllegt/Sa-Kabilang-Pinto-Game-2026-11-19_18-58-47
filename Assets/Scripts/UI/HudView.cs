using System.Collections.Generic;
using Skp.Dimensions;
using Skp.Enemies;
using Skp.Levels;
using Skp.Player;
using Skp.Skills;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace Skp.UI
{
    /// <summary>
    /// Gameplay HUD in the safe area with skills at top-left, hearts and flame at center, and score and pause
    /// at top-right. The objective and toast narrow when skills occupy the left edge. The boss has its own bar.
    /// </summary>
    public class HudView : MonoBehaviour
    {
        public const int MaxHearts = 8;
        internal const float FlameInset = 19f;
        public const float ObjectiveTop = 84f;
        public const float SkillsTop = 10f, SideMargin = 14f, LaneGap = 12f, ObjectivePad = 34f;
        const float CompactObjectiveTop = 63f, CompactSideMargin = 18f;
        const float CompactSkillWidth = 42f, CompactSkillGap = 4f;
        const float PauseInset = 69f, CenterWidth = 288f, ScoreWidth = 168f;

        [FormerlySerializedAs("livesScore")]
        public TextMeshProUGUI score;
        public TextMeshProUGUI objective, bossName;
        public Image[] hearts = new Image[MaxHearts];
        public Image flameFill;
        public RectTransform flameBar, objectiveBox, bossBar;
        public Image bossFill;
        RectTransform _bossTrack;
        int _bossHp = -1, _bossMaxHp;
        Vector2 _bossArea;
        bool _bossTouch;
        public PixelButton pause;
        public RectTransform skillsColumn, badgeGrid;
        [Tooltip("One chip per skill, in SkillIds.All order.")]
        public SkillChip[] chips = new SkillChip[0];

        int _skillKey = -1; // owned skills as a bit mask (no string per frame)
        int _objectiveKey = int.MinValue;
        bool _tall = true;
        bool _compact;
        LayoutElement _bannerSize;
        float _laneFor = -1;
        /// <summary>Distance from the top of the HUD to the bottom of the objective line.</summary>
        public float LaneBottom { get; private set; } = ObjectiveTop + 26f;
        /// <summary>Widest the centered objective and toast may be.</summary>
        public float LaneWidth { get; private set; } = 9999f;
        public bool TallChips => !_compact && _tall;

        int _vit = -1, _maxVit = -1, _flame = -1, _maxFlame = -1, _score = -1;
        string _objective;
        Sprite _heartFull, _heartEmpty;

        public void UseCompactLayout()
        {
            _compact = true;
            PlaceTopRow();

            var center = flameBar.GetComponentInParent<VerticalLayoutGroup>();
            center.spacing = 3;
            var mid = (RectTransform)center.transform;
            mid.sizeDelta = new Vector2(CenterWidth, 55);
            mid.anchoredPosition = new Vector2(0, -8);
            hearts[0].GetComponentInParent<HorizontalLayoutGroup>().spacing = 6;
            foreach (var heart in hearts) UiKit.Size(heart, 26, 23);
            UiKit.Size(flameBar, CenterWidth, 26);
            var topCenter = new Vector2(0.5f, 1);
            UiKit.Place(objectiveBox, topCenter, topCenter, new Vector2(0, -CompactObjectiveTop), new Vector2(314, 34));
            var objectiveLayout = objectiveBox.GetComponent<HorizontalLayoutGroup>();
            objectiveLayout.childAlignment = TextAnchor.MiddleCenter;
            objectiveLayout.padding = new RectOffset((int)ObjectivePad, (int)ObjectivePad, 5, 5);
            // The sliced sprite reports its source border height to ContentSizeFitter.
            // Give the measured text priority so the banner ends where the hint lane begins.
            _bannerSize = objectiveBox.GetComponent<LayoutElement>() ?? objectiveBox.gameObject.AddComponent<LayoutElement>();
            _bannerSize.minHeight = 0;

            var grid = badgeGrid.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(CompactSkillWidth, 36);
            grid.spacing = new Vector2(CompactSkillGap, 2);
            grid.constraintCount = 4;
            _laneFor = -1;
        }

        void PlaceTopRow()
        {
            // Existing scene instances may still contain the old level, dimension, and difficulty labels.
            var oldPlaque = transform.Find("Left");
            if (oldPlaque != null) oldPlaque.gameObject.SetActive(false);
            var right = score.transform.parent.GetComponent<VerticalLayoutGroup>();
            var oldDifficulty = right.transform.Find("Level");
            if (oldDifficulty != null) oldDifficulty.gameObject.SetActive(false);
            if (right.TryGetComponent(out ContentSizeFitter fit)) fit.enabled = false;
            right.padding = new RectOffset(20, 20, 4, 4);
            right.spacing = 0;
            right.childForceExpandWidth = true;
            right.childAlignment = TextAnchor.MiddleCenter;
            score.alignment = TextAlignmentOptions.Center;
            UiKit.Place((RectTransform)right.transform, Vector2.one, Vector2.one,
                new Vector2(-PauseInset, -12f), new Vector2(ScoreWidth, 40f));
            skillsColumn.anchoredPosition = new Vector2(_compact ? CompactSideMargin : SideMargin, -SkillsTop);
            _laneFor = -1;
        }

        internal static void PlacePauseButton(RectTransform rect) =>
            UiKit.Place(rect, Vector2.one, Vector2.one, new Vector2(-11, -4), Vector2.one * UiKit.MinTarget);

        public void UseHeartSprites(Sprite full, Sprite empty)
        {
            _heartFull = full;
            _heartEmpty = empty;
            _vit = _maxVit = -1;
        }

        public static HudView Build(Transform safe)
        {
            var th = UiKit.Theme;
            var root = UiKit.Rect(safe, "Hud");
            UiKit.Stretch(root);
            var h = root.gameObject.AddComponent<HudView>();

            // Skill chips share a compact grid with active skills first.
            var sk = UiKit.VStack(root, "Skills", 4, null, TextAnchor.UpperLeft);
            h.skillsColumn = (RectTransform)sk.transform;
            UiKit.Place(h.skillsColumn, new Vector2(0, 1), new Vector2(0, 1), new Vector2(SideMargin, -SkillsTop), new Vector2(140, 10));
            UiKit.Fit(sk);
            var grid = UiKit.Rect(sk.transform, "Badges");
            h.badgeGrid = grid;
            var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(SkillChip.BadgeTall, SkillChip.BadgeTall);
            gl.spacing = new Vector2(4, 4);
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            gl.constraintCount = 3;
            gl.startCorner = GridLayoutGroup.Corner.UpperLeft;
            gl.childAlignment = TextAnchor.UpperLeft;
            UiKit.Fit(gl);
            var lib = UiKit.SkillArt;
            var list = new List<SkillChip>();
            int activeCount = 0;
            foreach (var id in SkillIds.All)
            {
                bool act = SkillIds.IsActive(id);
                var chip = SkillChip.Build(grid, lib != null ? lib.Get(id) : null, id, act);
                if (act) chip.transform.SetSiblingIndex(activeCount++);
                chip.gameObject.SetActive(false);
                list.Add(chip);
            }
            h.chips = list.ToArray();
            sk.gameObject.SetActive(false);

            var mid = UiKit.VStack(root, "Center", 6, null, TextAnchor.UpperCenter);
            UiKit.Place((RectTransform)mid.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(232, 60));
            var row = UiKit.HStack(mid.transform, "Hearts", 2);
            for (int i = 0; i < MaxHearts; i++)
            {
                h.hearts[i] = UiKit.Picture(row.transform, "Heart" + i, th.heartFull, new Vector2(24, 24));
                h.hearts[i].gameObject.SetActive(i < 4);
            }
            var bar = UiKit.Fill(mid.transform, "FlameBar", th.shadow);
            h.flameBar = bar.rectTransform;
            UiKit.Size(bar, 224, 18);
            var outline = UiKit.Fill(bar.transform, "Edge", th.gold);
            UiKit.Stretch(outline.rectTransform);
            var back = UiKit.Fill(bar.transform, "Back", th.panel);
            UiKit.Stretch(back.rectTransform, 2, 2, 2, 2);
            h.flameFill = UiKit.Fill(bar.transform, "Fill", new Color32(0xe8, 0x9a, 0x3a, 0xff));
            var frt = h.flameFill.rectTransform;
            frt.anchorMin = new Vector2(0, 0); frt.anchorMax = new Vector2(1, 1);
            frt.offsetMin = new Vector2(2, 2); frt.offsetMax = new Vector2(-2, -2);

            h.pause = UiKit.Button(root, "Pause", "II", new Vector2(UiKit.MinTarget, UiKit.MinTarget), th.bodySize);
            PlacePauseButton((RectTransform)h.pause.transform);

            var right = UiKit.VStack(root, "Right");
            h.score = UiKit.Text(right.transform, "Score", Loc.Format("hud.score", 0), th.smallSize, th.text);
            h.score.textWrappingMode = TextWrappingModes.NoWrap;
            h.PlaceTopRow();

            var obj = UiKit.Fill(root, "Objective", new Color(0.03f, 0.02f, 0.05f, 0.9f));
            h.objectiveBox = obj.rectTransform;
            UiKit.Place(h.objectiveBox, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -ObjectiveTop), new Vector2(560, 26));
            var oh = obj.gameObject.AddComponent<HorizontalLayoutGroup>();
            oh.padding = new RectOffset(14, 14, 6, 6);
            oh.childControlWidth = oh.childControlHeight = true;
            oh.childForceExpandWidth = false;
            UiKit.Fit(oh);
            h.objective = UiKit.Text(obj.transform, "Text", "", th.tinySize, th.text);
            h.objective.textWrappingMode = TextWrappingModes.NoWrap;

            var boss = UiKit.Box(root, "BossBar", th.buttonBoxScale);
            h.bossBar = boss.rectTransform;
            UiKit.Place(h.bossBar, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 4), new Vector2(640, 52));
            h.bossName = UiKit.Label(boss.transform, "Name", Loc.Get("boss.name"), th.tinySize, th.text, TextAlignmentOptions.Top, false);
            h.bossName.outlineWidth = 0.25f;
            h.bossName.outlineColor = new Color32(0, 0, 0, 255);
            UiKit.Stretch(h.bossName.rectTransform, 8, 20, 8, 6);
            h.bossFill = UiKit.Fill(boss.transform, "Fill", th.danger);
            var brt = h.bossFill.rectTransform;
            brt.anchorMin = new Vector2(0, 0); brt.anchorMax = new Vector2(1, 0);
            brt.offsetMin = new Vector2(10, 8); brt.offsetMax = new Vector2(-10, 16);
            boss.gameObject.SetActive(false);
            // HUD text floats over the moving world: a black outline keeps it readable on any ledge or backdrop
            foreach (var t in new[] { h.score, h.objective })
            {
                t.outlineWidth = 0.25f;
                t.outlineColor = new Color32(0, 0, 0, 255);
            }
            return h;
        }

        public void SetLevel(LevelSession s)
        {
            if (!_compact) PlaceTopRow();
            _score = s.Sim.Score;
            score.text = Loc.Format("hud.score", _score);
            _vit = _maxVit = _flame = _maxFlame = -1;
            _objective = null; _skillKey = -1; _objectiveKey = int.MinValue; _laneFor = -1;
        }

        /// <summary>Writes the HUD from the simulation; cheap when nothing changed.</summary>
        public void Show(LevelSession s)
        {
            var sim = s.Sim;
            var th = UiKit.Theme;
            if (sim.MaxVitality != _maxVit || sim.Vitality != _vit)
            {
                _maxVit = sim.MaxVitality; _vit = sim.Vitality;
                for (int i = 0; i < hearts.Length; i++)
                {
                    hearts[i].gameObject.SetActive(i < _maxVit);
                    hearts[i].sprite = i < _vit ? (_heartFull ?? th.heartFull) : (_heartEmpty ?? th.heartEmpty);
                }
            }
            if (sim.Flame != _flame || sim.MaxFlame != _maxFlame)
            {
                _flame = sim.Flame; _maxFlame = sim.MaxFlame;
                float fraction = Mathf.Clamp01(_flame / (float)Mathf.Max(1, _maxFlame));
                if (_compact)
                {
                    // Resize the sliced artwork so the end stays rounded at every fill level.
                    var fill = flameFill.rectTransform;
                    fill.anchorMax = new Vector2(fraction, 1);
                    fill.offsetMax = new Vector2(Mathf.Lerp(FlameInset, -FlameInset, fraction), fill.offsetMax.y);
                    flameFill.enabled = fraction > 0;
                }
                else if (flameFill.type == Image.Type.Filled) flameFill.fillAmount = fraction;
                else
                {
                    flameFill.rectTransform.anchorMax = new Vector2(fraction, 1);
                    flameFill.color = _flame < 25 ? th.danger : (Color)new Color32(0xe8, 0x9a, 0x3a, 0xff);
                }
            }
            if (sim.Score != _score)
            {
                _score = sim.Score;
                score.text = Loc.Format("hud.score", _score);
            }
            ShowSkills(sim);
            // the objective text is formatted only when what it says changes (no string per frame)
            int ok = ObjectiveKey(s);
            if (ok != _objectiveKey)
            {
                _objectiveKey = ok;
                var o = Objective(s, includeRoomProgress: !_compact);
                if (o != _objective) { _objective = o; objective.text = o; _laneFor = -1; }
            }
            FitLanes();
        }

        /// <summary>Legacy chip sizing. The compact HUD uses a fixed icon grid and separate touch targets.</summary>
        public void SetTallChips(bool tall)
        {
            if (_tall == tall && _skillKey >= 0) return;
            _tall = tall;
            if (_compact) return;
            foreach (var c in chips) if (c != null) c.SetTall(tall);
            if (badgeGrid != null)
            {
                float b = tall ? SkillChip.BadgeTall : SkillChip.BadgeShort;
                badgeGrid.GetComponent<GridLayoutGroup>().cellSize = new Vector2(b, b);
            }
            _laneFor = -1;
        }

        void ShowSkills(PlayerSim sim)
        {
            int k = 0;
            for (int i = 0; i < SkillIds.All.Length; i++) if (sim.Has(SkillIds.All[i])) k |= 1 << i;
            if (k != _skillKey)
            {
                _skillKey = k;
                int visible = 0;
                for (int i = 0; i < chips.Length && i < SkillIds.All.Length; i++)
                {
                    bool own = sim.Has(SkillIds.All[i]);
                    if (chips[i] != null && chips[i].gameObject.activeSelf != own) chips[i].gameObject.SetActive(own);
                    if (own) visible++;
                }
                bool any = visible > 0;
                if (skillsColumn.gameObject.activeSelf != any) skillsColumn.gameObject.SetActive(any);
                if (_compact) badgeGrid.GetComponent<GridLayoutGroup>().constraintCount = Mathf.Clamp(visible, 1, 4);
                _laneFor = -1;
            }
            var st = sim.SkillTuning ?? SkillTuning.Default;
            int boltCost = sim.Has(SkillIds.TripleBolt) ? st.tripleBoltFlameCost : st.boltFlameCost;
            foreach (var c in chips)
            {
                if (c == null || !c.gameObject.activeSelf) continue;
                switch (c.skillId)
                {
                    case SkillIds.Veil:
                    case SkillIds.GreaterVeil:
                        c.Set(CooldownFraction(sim.VeilCooldown, sim.VeilCooldownDuration),
                            sim.VeilCooldown == 0, sim.Veiled);
                        break;
                    case SkillIds.Bolt:
                    case SkillIds.TripleBolt:
                        c.Set(CooldownFraction(sim.BoltCooldown, sim.BoltCooldownDuration),
                            sim.BoltCooldown == 0 && sim.Flame >= boltCost, false);
                        break;
                    case SkillIds.Swift:
                        c.Set(CooldownFraction(sim.DashCooldown, sim.DashCooldownDuration),
                            sim.DashCooldown == 0 && sim.DashTicks == 0 && sim.Flame >= st.swiftDashFlameCost, false);
                        break;
                }
            }
        }

        static float CooldownFraction(int remaining, int duration) => remaining / (float)Mathf.Max(1, duration);

        /// <summary>Width the skill column takes from the left edge (0 when no chip shows).</summary>
        public float SkillsWidth
        {
            get
            {
                if (skillsColumn == null || !skillsColumn.gameObject.activeSelf) return 0;
                var grid = badgeGrid.GetComponent<GridLayoutGroup>();
                int columns = grid.constraintCount;
                return columns * grid.cellSize.x + (columns - 1) * grid.spacing.x;
            }
        }

        /// <summary>
        /// Narrows the objective line (and, through <see cref="LaneWidth"/>, the toast) so neither reaches the chip
        /// column; a long objective wraps instead. Recomputed only when the text, the chips or the width change.
        /// </summary>
        public void FitLanes(bool force = false)
        {
            float width = ((RectTransform)transform).rect.width;
            if (width <= 0) return;
            if (!force && Mathf.Approximately(width, _laneFor)) return;
            _laneFor = width;
            float availableSide = (width - CenterWidth) * 0.5f - LaneGap;
            var right = (RectTransform)score.transform.parent;
            right.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Clamp(availableSide - PauseInset, 1, ScoreWidth));
            float side = SkillsWidth;
            float gutter = side > 0 ? (_compact ? CompactSideMargin : SideMargin) + side + LaneGap : 0;
            LaneWidth = width - 2 * Mathf.Max(gutter, SideMargin);
            var le = objective.GetComponent<LayoutElement>();
            float maxText = Mathf.Max(1, _compact ? Mathf.Min(540, LaneWidth) - 2 * ObjectivePad : LaneWidth - 28f);
            if (_compact) le.minWidth = Mathf.Min(314 - 2 * ObjectivePad, maxText);
            string text = objective.text ?? "";
            float natural = objective.GetPreferredValues(text).x;
            float h;
            if (natural > maxText)
            {
                objective.textWrappingMode = TextWrappingModes.Normal;
                le.preferredWidth = maxText;
                h = objective.GetPreferredValues(text, maxText, 0).y;
            }
            else
            {
                objective.textWrappingMode = TextWrappingModes.NoWrap;
                le.preferredWidth = -1;
                h = objective.GetPreferredValues(text).y;
            }
            if (_compact) _bannerSize.preferredHeight = h + 10f;
            LaneBottom = _compact ? CompactObjectiveTop + _bannerSize.preferredHeight : ObjectiveTop + h + 12f;
        }

        /// <summary>A number that changes exactly when <see cref="Objective"/> would say something else.</summary>
        public static int ObjectiveKey(LevelSession s)
        {
            var sim = s.Sim;
            int k = (int)(s.Boss?.State ?? BossState.Asleep);
            k = k * 8 + (int)sim.Dimension;
            k = k * 2 + (sim.HasClue ? 1 : 0);
            return k * 1024 + Mathf.Clamp(sim.Checkpoint, -1, 1000) + 1;
        }

        /// <summary>The objective line (prototype objective()).</summary>
        public static string Objective(LevelSession s, bool includeRoomProgress = true)
        {
            var sim = s.Sim;
            var L = s.Layout;
            if (s.Boss != null && s.Boss.Active)
                return Loc.Get(s.Boss.State switch
                {
                    BossState.Intro => "boss.awakens",
                    BossState.Idle => "boss.howto",
                    BossState.Toll => "boss.toll",
                    BossState.Stun => "boss.parry",
                    BossState.Dead => "obj.lastdoor",
                    _ => "obj.boss"
                });
            if (sim.Dimension == Dim.Spirit) return Loc.Get("obj.spirit");
            if (sim.Dimension == Dim.Inverted) return Loc.Get("obj.inverted");
            int cp = Mathf.Max(0, sim.Checkpoint);
            bool lastRoom = cp >= L.Rooms;
            if (s.Spec.boss && cp >= L.Rooms - 1) return Loc.Get("obj.arena");
            if (lastRoom && !s.Spec.boss) return L.NeedClue && !sim.HasClue ? Loc.Get("obj.findfinal") : Loc.Get("obj.final");
            if (L.NeedClue && !sim.HasClue && cp == L.ClueRoom) return Loc.Get("obj.findroom");
            return includeRoomProgress ? Loc.Format("obj.climb", Mathf.Min(cp + 1, L.Rooms), L.Rooms) : Loc.Get("obj.climb.short");
        }

        void BuildBossTrack()
        {
            _bossTrack = UiKit.Fill(bossBar, "Health track", new Color32(33, 10, 26, 255)).rectTransform;
            bossFill.transform.SetParent(_bossTrack, false);
            UiKit.Stretch(bossFill.rectTransform);
            for (int i = 1; i < 10; i++)
            {
                var tick = UiKit.Fill(_bossTrack, "Division", new Color32(52, 12, 29, 155)).rectTransform;
                tick.anchorMin = new Vector2(i / 10f, 0);
                tick.anchorMax = new Vector2(i / 10f, 1);
                tick.sizeDelta = new Vector2(1, 0);
                tick.anchoredPosition = Vector2.zero;
            }
            bossName.alignment = TextAlignmentOptions.Center;
            bossName.enableAutoSizing = true;
            bossName.fontSizeMin = 11;
        }

        public void SetBoss(Bellkeeper boss, bool touch = false)
        {
            bool visible = boss != null && boss.Active && !boss.Dead;
            if (bossBar.gameObject.activeSelf != visible) bossBar.gameObject.SetActive(visible);
            if (!visible) return;
            var area = ((RectTransform)transform).rect.size;
            if (_bossTrack == null || _bossArea != area || _bossTouch != touch)
            {
                if (_bossTrack == null) BuildBossTrack();
                _bossArea = area;
                _bossTouch = touch;
                // Stay below the arena floor and inside the gap between the thumb controls.
                float width = touch ? Mathf.Min(area.x * 0.6f, area.x - 344f) : area.x * 0.7f;
                float height = Mathf.Clamp(area.y * 0.097f, 34, touch ? 37 : 54);
                UiKit.Place(bossBar, new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                    new Vector2(0, 3), new Vector2(Mathf.Max(180, width), height));
                float split = height * 0.46f;
                UiKit.Stretch(_bossTrack, 14, 6, 14, height - split);
                UiKit.Stretch(bossName.rectTransform, 12, split, 12, 2);
                bossName.fontSizeMax = touch ? 16 : 20;
            }
            if (_bossHp == boss.Hp && _bossMaxHp == boss.MaxHp) return;
            _bossHp = boss.Hp;
            _bossMaxHp = boss.MaxHp;
            bossName.text = $"{Loc.Get("boss.name")}     {_bossHp} / {_bossMaxHp} HP";
            bossFill.rectTransform.anchorMax = new Vector2(boss.Fraction, 1);
        }
    }
}
