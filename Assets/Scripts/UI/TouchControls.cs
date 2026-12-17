using System;
using Skp.Save;
using Skp.Player;
using Skp.Skills;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Skp.UI
{
    /// <summary>
    /// One virtual-gamepad button per visible control, with a separate swipe shortcut for Dash.
    /// </summary>
    public class TouchControls : MonoBehaviour, ICanvasRaycastFilter
    {
        const float GuideSeconds = 4f;
        const float GuideFadeSeconds = 0.5f;
        static readonly Vector2Int StartupNoteSize = new Vector2Int(430, 104);
        static Sprite _startupNoteBorder;
        static Sprite[] _art;

        [Serializable]
        public struct Slot
        {
            public RectTransform rect;
            public Vector2 anchor, position;
        }

        [Tooltip("Root holding the buttons.")]
        public GameObject buttons;
        public Slot[] slots = new Slot[0];
        [Tooltip("The contextual door button.")]
        public GameObject door;
        [Tooltip("Skill buttons, shown once the skill is learned.")]
        public GameObject veil, bolt;
        public bool forceShow;

        TouchGesturePad _dashPad;
        GameObject _dashButton;
        CanvasGroup _startupNote;
        TMP_Text _startupHint;
        float _guideRemaining;
        LanternTouchFace _doorFace, _dashFace, _wardFace, _veilFace, _boltFace;

        internal int TakeDashDirection() => _dashPad != null ? _dashPad.TakeDashDirection() : 0;
        internal RectTransform PauseTarget { get; set; }

        // The pause button stays reachable if a saved placement shifts over it after a screen or hand change.
        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera) =>
            PauseTarget == null || !PauseTarget.gameObject.activeInHierarchy ||
            !RectTransformUtility.RectangleContainsScreenPoint(PauseTarget, screenPoint, eventCamera);

        internal static Sprite HudSprite(string name)
        {
            if (_art == null || _art.Length == 0 || _art[0] == null)
                _art = Resources.LoadAll<Sprite>("UI/ObsidianHud");
            return Array.Find(_art, sprite => sprite.name == name);
        }

        internal void PaintLanternAvailability(PlayerSim sim)
        {
            var tuning = sim.SkillTuning ?? SkillTuning.Default;
            int dashCost = sim.Has(SkillIds.Swift) ? tuning.swiftDashFlameCost : sim.Tuning.dashFlameCost;
            int boltCost = sim.Has(SkillIds.TripleBolt) ? tuning.tripleBoltFlameCost : tuning.boltFlameCost;
            bool canDash = sim.DashTicks == 0 && sim.DashCooldown == 0 && sim.Flame >= dashCost;
            _dashFace?.SetCooldown(sim.DashCooldown, sim.DashCooldownDuration);
            _wardFace?.SetCooldown(sim.WardCooldown, PlayerTuning.Ticks(sim.Tuning.wardCooldown));
            _veilFace?.SetCooldown(sim.VeilCooldown, sim.VeilCooldownDuration);
            _boltFace?.SetCooldown(sim.BoltCooldown, sim.BoltCooldownDuration);
            _dashFace?.SetAvailable(canDash);
            _wardFace?.SetAvailable(sim.WardCooldown == 0);
            _veilFace?.SetAvailable(sim.VeilCooldown == 0);
            _boltFace?.SetAvailable(sim.BoltCooldown == 0 && sim.Flame >= boltCost);
        }

        TouchMode _mode = TouchMode.Auto;
        bool _left;
        bool _useDashButton = true;
        bool _playing = true;
        string _lastHint;
        Image[] _hintRings;
        TouchHudLayout _layout;

        public static bool TouchAvailable => Application.isEditor || UnityEngine.Device.Application.isMobilePlatform || Touchscreen.current != null;

        public bool Wanted => forceShow || _mode == TouchMode.On || (_mode == TouchMode.Auto && TouchAvailable);
        public bool LeftHanded => _left;

        void OnEnable() => Refresh();

        public void Apply(GameSettings s)
        {
            _mode = s.touch;
            _layout = s.obsidianHud;
            _useDashButton = s.dashButton;
            if (_left != s.leftHanded)
            {
                _dashPad?.ResetGesture();
                _left = s.leftHanded;
            }
            Layout();
            Refresh();
        }

        public void Layout()
        {
            if (buttons == null) return;
            if (_dashPad == null)
            {
                _dashPad = CreateSwipePad();
                _startupNote = CreateStartupNote();
                _dashPad.transform.SetAsFirstSibling();
                foreach (var slot in slots)
                {
                    if (slot.rect == null || !Enum.TryParse(slot.rect.name, out TouchHudButton action)) continue;
                    StyleAction(slot.rect, action);
                    if (IsDirection(action)) slot.rect.gameObject.SetActive(true);
                }
            }

            var swipe = (RectTransform)_dashPad.transform;
            UiKit.Place(swipe, _left ? Vector2.zero : Vector2.right, Vector2.one * 0.5f,
                new Vector2(_left ? 165f : -165f, 284f), new Vector2(232f, 58f));
            foreach (var slot in slots)
                if (slot.rect != null && Enum.TryParse(slot.rect.name, out TouchHudButton action))
                    PlaceAction(slot.rect, action, _layout, _left);
            if (_dashButton != null) _dashButton.SetActive(_useDashButton);
            UpdateStartupNote();
        }

        internal static void PlaceAction(RectTransform rect, TouchHudButton action, TouchHudLayout layout, bool leftHanded)
        {
            var custom = layout.Get(action);
            float scale = custom.SizePercent / 100f;
            var size = Vector2.one * scale * (action switch
            {
                TouchHudButton.Jump => 156f,
                TouchHudButton.Left or TouchHudButton.Right or TouchHudButton.Door or TouchHudButton.Down => 76f,
                _ => 72f,
            });
            if (!rect.TryGetComponent(out CanvasGroup opacity))
                opacity = rect.gameObject.AddComponent<CanvasGroup>();
            opacity.alpha = custom.OpacityPercent / 100f;
            if (rect.TryGetComponent(out LanternTouchFace face))
                face.ScaleDetails(scale);
            var position = custom.position;
            if (custom.customized && !float.IsNaN(position.x) && !float.IsNaN(position.y))
            {
                var anchor = new Vector2(Mathf.Clamp01(position.x), Mathf.Clamp01(position.y));
                if (leftHanded) anchor.x = 1f - anchor.x;
                var center = Vector2.one * 0.5f;
                // Keep the whole button inside the safe area, including at the four screen edges.
                UiKit.Place(rect, anchor, center, Vector2.Scale(center - anchor, size), size);
                return;
            }

            // Measured from the bottom corners of the reference safe area at 540 units high.
            // Keep each thumb cluster together when the screen gets wider.
            var offset = action switch
            {
                TouchHudButton.Left => new Vector2(leftHanded ? 198 : 72, 139),
                TouchHudButton.Right => new Vector2(leftHanded ? 72 : 198, 139),
                TouchHudButton.Door => new Vector2(135, 207),
                TouchHudButton.Down => new Vector2(135, 71),
                TouchHudButton.Jump => new Vector2(-135, 94),
                TouchHudButton.Dash => new Vector2(-258, 84),
                TouchHudButton.Ward => new Vector2(-241, 164),
                TouchHudButton.Veil => new Vector2(-174, 213),
                TouchHudButton.Bolt => new Vector2(-93, 213),
                _ => throw new ArgumentOutOfRangeException(nameof(action)),
            };
            // Enlarging Jump in the editor must keep its lower rim above the safe edge.
            offset.y = Mathf.Max(offset.y, size.y * 0.5f);
            if (leftHanded) offset.x = -offset.x;
            UiKit.Place(rect, offset.x > 0 ? Vector2.zero : Vector2.right, Vector2.one * 0.5f, offset, size);
        }

        TouchGesturePad CreateSwipePad()
        {
            var rect = UiKit.Rect(buttons.transform, "Dash Gesture");
            var hitArea = rect.gameObject.AddComponent<Image>();
            hitArea.color = Color.clear;
            hitArea.canvasRenderer.cullTransparentMesh = false;
            return rect.gameObject.AddComponent<TouchGesturePad>();
        }

        CanvasGroup CreateStartupNote()
        {
            var th = UiKit.Theme;
            var center = Vector2.one * 0.5f;
            var panel = th.panel;
            panel.a = 0.70f;
            var backing = UiKit.Fill(buttons.transform, "Gesture note", panel);
            UiKit.Place(backing.rectTransform, center, center, Vector2.zero, (Vector2)StartupNoteSize);
            if (_startupNoteBorder == null)
                _startupNoteBorder = TouchControlShape.CreateDashedOutline(StartupNoteSize);
            var border = UiKit.Picture(backing.transform, "Dashed border", _startupNoteBorder, (Vector2)StartupNoteSize);
            border.color = th.gold;
            UiKit.Stretch(border.rectTransform);
            var group = backing.gameObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            var label = _startupHint = UiKit.Label(backing.transform, "Hint", "", 20f, th.text, wrap: false);
            if (th.displayFont != null) label.font = th.displayFont;
            label.enableAutoSizing = true;
            label.fontSizeMin = 11f;
            label.fontSizeMax = 20f;
            label.lineSpacing = 0f;
            UiKit.Stretch(label.rectTransform, 18f, 8f, 18f, 10f);
            backing.gameObject.SetActive(false);
            return group;
        }

        void UpdateStartupNote()
        {
            if (_startupHint == null) return;
            var key = _dashButton != null && _dashButton.activeSelf ? "touch.dashButtonNote" : "touch.gestureNote";
            _startupHint.text = Loc.Get(_left ? key + ".leftHanded" : key);
        }

        internal void ShowStartupGuide()
        {
            if (_startupNote == null) return;
            _guideRemaining = GuideSeconds;
            _startupNote.alpha = 1f;
            _startupNote.gameObject.SetActive(true);
        }

        internal void AdvanceStartupGuide(float seconds, bool reducedFlash)
        {
            if (_guideRemaining <= 0f) return;
            _guideRemaining = Mathf.Max(0f, _guideRemaining - seconds);
            if (_guideRemaining == 0f)
            {
                _startupNote.gameObject.SetActive(false);
                return;
            }

            float elapsed = GuideSeconds - _guideRemaining;
            float pulse = reducedFlash ? 1f : 0.92f + 0.08f * Mathf.Cos(2f * Mathf.PI * elapsed);
            float fade = Mathf.Clamp01(_guideRemaining / GuideFadeSeconds);
            _startupNote.alpha = pulse * fade;
        }

        void StyleAction(RectTransform rect, TouchHudButton mark)
        {
            if (rect.TryGetComponent(out Image rectangularFace)) rectangularFace.enabled = false;
            var oldLabel = rect.GetComponentInChildren<TMP_Text>(true);
            if (oldLabel != null) oldLabel.gameObject.SetActive(false);
            var face = CreateActionFace(rect, mark);
            switch (mark)
            {
                case TouchHudButton.Door: _doorFace = face; break;
                case TouchHudButton.Dash: _dashButton = rect.gameObject; _dashFace = face; break;
                case TouchHudButton.Ward: _wardFace = face; break;
                case TouchHudButton.Veil: _veilFace = face; break;
                case TouchHudButton.Bolt: _boltFace = face; break;
            }
        }

        internal static bool IsDirection(TouchHudButton action) => action is
            TouchHudButton.Left or TouchHudButton.Right or TouchHudButton.Door or TouchHudButton.Down;

        internal static LanternTouchFace CreateActionFace(RectTransform rect, TouchHudButton action)
        {
            var art = UiKit.Picture(rect, "Round face", HudSprite(action.ToString()), Vector2.zero);
            UiKit.Stretch(art.rectTransform);
            art.raycastTarget = true;
            var face = rect.gameObject.AddComponent<LanternTouchFace>();
            face.Initialize(art, action == TouchHudButton.Door);
            if (action is TouchHudButton.Dash or TouchHudButton.Ward or TouchHudButton.Veil or TouchHudButton.Bolt)
                face.AddCooldown();
            return face;
        }

        /// <summary>Shows skill buttons only once the corresponding skill is learned.</summary>
        public void SetSkills(bool hasVeil, bool hasBolt)
        {
            if (veil != null && veil.activeSelf != hasVeil) veil.SetActive(hasVeil);
            if (bolt != null && bolt.activeSelf != hasBolt) bolt.SetActive(hasBolt);
        }

        // Highlight the real controls at their saved positions. The rings never receive input.
        internal void HighlightInstruction(string text)
        {
            if (_lastHint == text) return;
            _lastHint = text;
            _hintRings ??= new Image[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                var rect = slots[i].rect;
                if (rect == null) continue;
                bool show = !string.IsNullOrEmpty(text) && text.Contains(rect.name.ToUpperInvariant());
                if (show && _hintRings[i] == null)
                {
                    var ring = _hintRings[i] = UiKit.Picture(rect, "Hint ring", TouchControlShape.StrokeSprite, Vector2.zero);
                    ring.color = new Color32(255, 226, 131, 255);
                    UiKit.Stretch(ring.rectTransform, -5, -5, -5, -5);
                }
                if (_hintRings[i] != null) _hintRings[i].enabled = show;
            }
        }

        public void SetPlaying(bool playing, bool nearDoor)
        {
            _doorFace?.SetAvailable(nearDoor);
            _playing = playing;
            Refresh();
        }

        public void Refresh()
        {
            bool visible = Wanted && _playing;
            if (buttons != null && buttons.activeSelf != visible) buttons.SetActive(visible);
        }
    }
}
