using System.Collections.Generic;
using Skp.Dimensions;
using Skp.Levels;
using Skp.Player;
using Skp.Skills;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Skp.UI
{
    /// <summary>
    /// Gameplay HUD in the top band of the safe area: level name and dimension (left) with the skill chips
    /// under them, hearts and flame bar (center), level and difficulty, lives and score (right), the pause
    /// button top-right, the objective line under it (its own lane, the toast has the next one) and the boss bar
    /// (boss level only). While chips show, the objective and toast lanes narrow so they never reach the chip
    /// column. Values are written only when they change.
    /// </summary>
    public class HudView : MonoBehaviour
    {
        public const int MaxHearts = 8;
        internal const float FlameInset = 3f;
        public const float ObjectiveTop = 84f;
        public const float SkillsTop = 48f, SideMargin = 14f, LaneGap = 12f, ObjectivePad = 14f;
        const float CompactObjectiveTop = 76f, CompactSideMargin = 18f;
        const float CompactSkillWidth = 42f, CompactSkillGap = 5f;
        const float PauseInset = 76f, CenterWidth = 230f;

        public TextMeshProUGUI levelName, dimension, levelLabel, livesScore, objective, bossName;
        public Image[] hearts = new Image[MaxHearts];
        public Image flameFill;
        public RectTransform flameBar, objectiveBox, bossBar;
        public Image bossFill;
        public PixelButton pause;
        public RectTransform skillsColumn, badgeGrid;
        [Tooltip("One chip per skill, in SkillIds.All order.")]
        public SkillChip[] chips = new SkillChip[0];

        int _skillKey = -1; // owned skills as a bit mask (no string per frame)
        int _objectiveKey = int.MinValue;
        bool _tall = true;
        bool _compact;
        float _laneFor = -1;
        /// <summary>Distance from the top of the HUD to the bottom of the objective line.</summary>
        public float LaneBottom { get; private set; } = ObjectiveTop + 26f;
        /// <summary>Widest the centered objective and toast may be.</summary>
        public float LaneWidth { get; private set; } = 9999f;
        public bool TallChips => !_compact && _tall;

        int _vit = -1, _maxVit = -1, _flame = -1, _maxFlame = -1, _score = -1, _lives = -2;
        Dim _dim = (Dim)(-1);
        string _objective;
        Sprite _heartFull, _heartEmpty;

        public void UseCompactLayout()
        {
            _compact = true;
            var left = levelName.transform.parent.GetComponent<VerticalLayoutGroup>();
            var right = levelLabel.transform.parent.GetComponent<VerticalLayoutGroup>();
            left.padding = new RectOffset(16, 16, 3, 3);
            right.padding = new RectOffset(16, 16, 3, 3);
            left.spacing = 0;
            right.spacing = 0;
            left.childForceExpandWidth = right.childForceExpandWidth = true;
            var rightAnchor = Vector2.one;
            UiKit.Place((RectTransform)left.transform, Vector2.up, Vector2.up, new Vector2(CompactSideMargin, -10), new Vector2(274, 64));
            UiKit.Place((RectTransform)right.transform, rightAnchor, rightAnchor, new Vector2(-PauseInset, -10), new Vector2(216, 60));

            var center = flameBar.GetComponentInParent<VerticalLayoutGroup>();
            center.spacing = 8;
            ((RectTransform)center.transform).sizeDelta = new Vector2(CenterWidth, 60);
            hearts[0].GetComponentInParent<HorizontalLayoutGroup>().spacing = 5;
            foreach (var heart in hearts) UiKit.Size(heart, 25, 25);
            UiKit.Size(flameBar, CenterWidth, 17);
            var topCenter = new Vector2(0.5f, 1);
            UiKit.Place(objectiveBox, topCenter, topCenter, new Vector2(0, -CompactObjectiveTop), new Vector2(314, 34));
            var objectiveLayout = objectiveBox.GetComponent<HorizontalLayoutGroup>();
            objectiveLayout.childAlignment = TextAnchor.MiddleCenter;
            objectiveLayout.padding = new RectOffset(14, 14, 5, 5);

            skillsColumn.anchoredPosition = new Vector2(CompactSideMargin + 12, -75);
            var grid = badgeGrid.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(CompactSkillWidth, 36);
            grid.spacing = new Vector2(CompactSkillGap, 5);
            grid.constraintCount = 4;
            _laneFor = -1;
        }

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

            var left = UiKit.VStack(root, "Left", 4, null, TextAnchor.UpperLeft);
            UiKit.Place((RectTransform)left.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -10), new Vector2(270, 60));
            UiKit.Fit(left, false, true);
            h.levelName = UiKit.Text(left.transform, "LevelName", "Fiesta Night", th.smallSize, th.text, TextAlignmentOptions.Left);
            h.levelName.textWrappingMode = TextWrappingModes.NoWrap;
            h.dimension = UiKit.Text(left.transform, "Dimension", "WAKING WORLD", th.tinySize, th.gold, TextAlignmentOptions.Left);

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
            UiKit.Place((RectTransform)h.pause.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-12, -8), new Vector2(UiKit.MinTarget, UiKit.MinTarget));

            var right = UiKit.VStack(root, "Right", 6, null, TextAnchor.UpperRight);
            UiKit.Place((RectTransform)right.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-12 - UiKit.MinTarget - 12, -12), new Vector2(204, 40));
            UiKit.Fit(right, false, true);
            h.levelLabel = UiKit.Text(right.transform, "Level", "1 / 9 - Standard", th.tinySize, th.text, TextAlignmentOptions.Right);
            h.livesScore = UiKit.Text(right.transform, "LivesScore", "Lives 5  Score 0", th.tinySize, th.text, TextAlignmentOptions.Right);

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
            UiKit.Place(h.bossBar, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 222), new Vector2(240, 44)); // above both rows of thumb buttons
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
            foreach (var t in new[] { h.levelName, h.dimension, h.levelLabel, h.livesScore, h.objective })
            {
                t.outlineWidth = 0.25f;
                t.outlineColor = new Color32(0, 0, 0, 255);
            }
            return h;
        }

        public void SetLevel(LevelSession s)
        {
            levelName.text = s.Spec.name;
            string diff = Loc.Get("diff." + (s.DifficultyKey == "endless" ? "endless" : s.DifficultyKey));
            diff = diff.Length > 1 ? diff.Substring(0, 1) + diff.Substring(1).ToLowerInvariant() : diff;
            levelLabel.text = !_compact && s.Level >= 0 ? Loc.Format("hud.level", s.Level + 1, diff) : diff;
            _vit = _maxVit = _flame = _maxFlame = _score = -1; _lives = -2; _dim = (Dim)(-1); _objective = null; _skillKey = -1; _objectiveKey = int.MinValue; _laneFor = -1;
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
            int lives = sim.InfiniteLives ? -1 : sim.Lives;
            if (lives != _lives || sim.Score != _score)
            {
                _lives = lives; _score = sim.Score;
                if (lives < 0) livesScore.SetText(Loc.Get(_compact ? "hud.score" : "hud.lives.inf"), (float)_score);
                else livesScore.SetText(Loc.Get("hud.lives"), (float)lives, (float)_score);
            }
            if (sim.Dimension != _dim)
            {
                _dim = sim.Dimension;
                dimension.text = Loc.Get("hud.dim." + (int)_dim);
                dimension.color = _dim == Dim.Spirit ? th.teal : _dim == Dim.Inverted ? th.violet :
                    _compact ? (Color)GameplayUiSkin.HudInk : th.gold;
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
            foreach (var c in chips)
            {
                if (c == null || !c.active || !c.gameObject.activeSelf) continue;
                if (c.skillId == SkillIds.Veil)
                {
                    float max = PlayerTuning.Ticks(sim.Has(SkillIds.GreaterVeil) ? st.greaterVeilCooldown : st.veilCooldown);
                    c.Set(sim.VeilCooldown / Mathf.Max(1f, max), sim.VeilCooldown == 0, sim.VeilTicks > 0);
                }
                else
                {
                    bool spread = sim.Has(SkillIds.TripleBolt);
                    float max = PlayerTuning.Ticks(spread ? st.tripleBoltCooldown : st.boltCooldown);
                    int cost = spread ? st.tripleBoltFlameCost : st.boltFlameCost;
                    c.Set(sim.BoltCooldown / Mathf.Max(1f, max), sim.BoltCooldown == 0 && sim.Flame >= cost, false);
                }
            }
        }

        /// <summary>Width the skill column takes from the left edge (0 when no chip shows).</summary>
        public float SkillsWidth
        {
            get
            {
                if (skillsColumn == null || !skillsColumn.gameObject.activeSelf) return 0;
                var grid = badgeGrid.GetComponent<GridLayoutGroup>();
                int columns = grid.constraintCount;
                return columns * grid.cellSize.x + (columns - 1) * grid.spacing.x + (_compact ? 12 : 0);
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
            if (_compact)
            {
                float availableSide = (width - CenterWidth) * 0.5f - LaneGap;
                var left = (RectTransform)levelName.transform.parent;
                var right = (RectTransform)levelLabel.transform.parent;
                left.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Clamp(availableSide - CompactSideMargin, 1, 274));
                right.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Clamp(availableSide - PauseInset, 1, 216));
            }
            float side = SkillsWidth;
            float gutter = side > 0 ? (_compact ? CompactSideMargin : SideMargin) + side + LaneGap : 0;
            LaneWidth = side > 0 ? width - 2 * gutter : 9999f;
            var le = objective.GetComponent<LayoutElement>();
            float maxText = Mathf.Max(1, (_compact ? Mathf.Min(380, LaneWidth) : LaneWidth) - 2 * ObjectivePad);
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
            LaneBottom = _compact ? CompactObjectiveTop + h + 10f : ObjectiveTop + h + 12f;
        }

        /// <summary>A number that changes exactly when <see cref="Objective"/> would say something else.</summary>
        public static int ObjectiveKey(LevelSession s)
        {
            var sim = s.Sim;
            int k = s.Boss != null ? (s.Boss.Dead ? 2 : s.Boss.Active ? 1 : 0) : 0;
            k = k * 8 + (int)sim.Dimension;
            k = k * 2 + (sim.HasClue ? 1 : 0);
            return k * 1024 + Mathf.Clamp(sim.Checkpoint, -1, 1000) + 1;
        }

        /// <summary>The objective line (prototype objective()).</summary>
        public static string Objective(LevelSession s, bool includeRoomProgress = true)
        {
            var sim = s.Sim;
            var L = s.Layout;
            if (s.Boss != null && s.Boss.Active && !s.Boss.Dead) return Loc.Get("obj.boss");
            if (s.Boss != null && s.Boss.Dead) return Loc.Get("obj.lastdoor");
            if (sim.Dimension == Dim.Spirit) return Loc.Get("obj.spirit");
            if (sim.Dimension == Dim.Inverted) return Loc.Get("obj.inverted");
            int cp = Mathf.Max(0, sim.Checkpoint);
            bool lastRoom = cp >= L.Rooms;
            if (s.Spec.boss && cp >= L.Rooms - 1) return Loc.Get("obj.arena");
            if (lastRoom && !s.Spec.boss) return L.NeedClue && !sim.HasClue ? Loc.Get("obj.findfinal") : Loc.Get("obj.final");
            if (L.NeedClue && !sim.HasClue && cp == L.ClueRoom) return Loc.Get("obj.findroom");
            return includeRoomProgress ? Loc.Format("obj.climb", Mathf.Min(cp + 1, L.Rooms), L.Rooms) : Loc.Get("obj.climb.short");
        }

        public void SetBoss(bool visible, float fraction)
        {
            if (bossBar.gameObject.activeSelf != visible) bossBar.gameObject.SetActive(visible);
            if (visible) bossFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(fraction), 0);
        }
    }
}
