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
    /// Touch-only drag and swipe pads with virtual-gamepad action buttons.
    /// </summary>
    public class TouchControls : MonoBehaviour, ICanvasRaycastFilter
    {
        const float GuideSeconds = 4f;
        const float GuideFadeSeconds = 0.5f;
        static readonly Vector2Int StartupNoteSize = new Vector2Int(310, 66);
        static Sprite _startupNoteBorder;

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

        TouchGesturePad _movePad, _dashPad;
        GameObject _dashButton;
        CanvasGroup _startupNote;
        TMP_Text _startupHint;
        float _guideRemaining;
        LanternTouchFace _dashFace, _wardFace, _veilFace, _boltFace;

        internal int MoveDirection => _movePad != null ? _movePad.MoveDirection : 0;
        internal int TakeDashDirection() => _dashPad != null ? _dashPad.TakeDashDirection() : 0;
        internal RectTransform PauseTarget { get; set; }

        // The pause button stays reachable if a saved placement shifts over it after a screen or hand change.
        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera) =>
            PauseTarget == null || !PauseTarget.gameObject.activeInHierarchy ||
            !RectTransformUtility.RectangleContainsScreenPoint(PauseTarget, screenPoint, eventCamera);

        internal void UseActionIcons(Sprite veilIcon, Sprite boltIcon)
        {
            Layout();
            _veilFace?.UseIcon(veilIcon);
            _boltFace?.UseIcon(boltIcon);
        }

        internal void PaintLanternAvailability(PlayerSim sim)
        {
            var tuning = sim.SkillTuning ?? SkillTuning.Default;
            int dashCost = sim.Has(SkillIds.Swift) ? tuning.swiftDashFlameCost : sim.Tuning.dashFlameCost;
            int boltCost = sim.Has(SkillIds.TripleBolt) ? tuning.tripleBoltFlameCost : tuning.boltFlameCost;
            bool canDash = sim.DashTicks == 0 && sim.DashCooldown == 0 && sim.Flame >= dashCost;
            _dashFace?.SetAvailable(canDash);
            _wardFace?.SetAvailable(sim.WardCooldown == 0);
            _veilFace?.SetAvailable(sim.VeilCooldown == 0);
            _boltFace?.SetAvailable(sim.BoltCooldown == 0 && sim.Flame >= boltCost);
        }

        TouchMode _mode = TouchMode.Auto;
        bool _left;
        bool _useDashButton, _hasSwift;
        bool _playing = true;
        TouchHudLayout _layout;

        public static bool TouchAvailable => UnityEngine.Device.Application.isMobilePlatform || Touchscreen.current != null;

        public bool Wanted => forceShow || _mode == TouchMode.On || (_mode == TouchMode.Auto && TouchAvailable);
        public bool LeftHanded => _left;

        void OnEnable() => Refresh();

        public void Apply(GameSettings s)
        {
            _mode = s.touch;
            _layout = s.touchHud;
            _useDashButton = s.dashButton;
            if (_left != s.leftHanded)
            {
                _movePad?.ResetGesture();
                _dashPad?.ResetGesture();
                _left = s.leftHanded;
            }
            Layout();
            Refresh();
        }

        public void Layout()
        {
            if (buttons == null) return;
            if (_movePad == null)
            {
                _movePad = CreatePad("Move Gesture", false);
                _dashPad = CreatePad("Dash Gesture", true);
                _startupNote = CreateStartupNote();
                // An action placed over either gesture zone receives taps before that zone.
                _movePad.transform.SetAsFirstSibling();
                _dashPad.transform.SetAsFirstSibling();
                foreach (var slot in slots)
                {
                    if (slot.rect == null || !Enum.TryParse(slot.rect.name, out LanternMark mark) || mark > LanternMark.Door) continue;
                    if (mark == LanternMark.Left || mark == LanternMark.Right)
                        slot.rect.gameObject.SetActive(false);
                    else StyleAction(slot.rect, mark);
                }
            }

            Place((RectTransform)_movePad.transform, false, new Vector2(162f, 118f), new Vector2(260f, 152f));
            Place((RectTransform)_dashPad.transform, true, new Vector2(-165f, 252f), new Vector2(232f, 58f));
            foreach (var slot in slots)
            {
                if (slot.rect == null) continue;
                if (Enum.TryParse(slot.rect.name, out TouchHudButton action))
                {
                    PlaceAction(slot.rect, action, _layout, _left);
                    continue;
                }
                switch (slot.rect.name)
                {
                    case "Left": case "Right": break;
                    default:
                        var anchor = _left ? new Vector2(1f - slot.anchor.x, slot.anchor.y) : slot.anchor;
                        var position = _left ? new Vector2(-slot.position.x, slot.position.y) : slot.position;
                        UiKit.Place(slot.rect, anchor, Vector2.one * 0.5f, position, slot.rect.sizeDelta);
                        break;
                }
            }
            RefreshDashControl();
            UpdateStartupNote();
        }

        internal static void PlaceAction(RectTransform rect, TouchHudButton action, TouchHudLayout layout, bool leftHanded)
        {
            var custom = layout.Get(action);
            float scale = custom.SizePercent / 100f;
            var size = Vector2.one * scale * (action switch
            {
                TouchHudButton.Jump => 112f,
                TouchHudButton.Door => 68f,
                _ => 76f,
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

            var offset = action switch
            {
                TouchHudButton.Jump => new Vector2(-107f, 87f),
                TouchHudButton.Ward => new Vector2(-237f, 96f),
                TouchHudButton.Veil => new Vector2(-207f, 182f),
                TouchHudButton.Door => new Vector2(-323f, 96f),
                TouchHudButton.Dash => new Vector2(-321f, 183f),
                _ => new Vector2(-93f, 183f),
            };
            if (leftHanded) offset.x = -offset.x;
            UiKit.Place(rect, leftHanded ? Vector2.zero : Vector2.right, Vector2.one * 0.5f, offset, size);
        }

        void Place(RectTransform rect, bool actionSide, Vector2 position, Vector2 size)
        {
            var anchor = new Vector2(actionSide != _left ? 1f : 0f, 0f);
            if (_left) position.x = -position.x;
            UiKit.Place(rect, anchor, Vector2.one * 0.5f, position, size);
        }

        TouchGesturePad CreatePad(string name, bool swipe)
        {
            var rect = UiKit.Rect(buttons.transform, name);
            var hitArea = rect.gameObject.AddComponent<Image>();
            hitArea.color = Color.clear;
            hitArea.canvasRenderer.cullTransparentMesh = false;
            var pad = rect.gameObject.AddComponent<TouchGesturePad>();
            pad.Swipe = swipe;
            return pad;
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

        void StyleAction(RectTransform rect, LanternMark mark)
        {
            if (rect.TryGetComponent(out Image rectangularFace)) rectangularFace.enabled = false;
            var face = CreateActionFace(rect, mark, rect.GetComponentInChildren<TMP_Text>(true));
            switch (mark)
            {
                case LanternMark.Dash: _dashButton = rect.gameObject; _dashFace = face; break;
                case LanternMark.Ward: _wardFace = face; break;
                case LanternMark.Veil: _veilFace = face; break;
                case LanternMark.Bolt: _boltFace = face; break;
            }
        }

        internal static LanternTouchFace CreateActionFace(RectTransform rect, LanternMark mark, TMP_Text label)
        {
            var th = UiKit.Theme;
            var shapeRect = UiKit.Rect(rect, "Round face");
            shapeRect.SetAsFirstSibling();
            UiKit.Stretch(shapeRect);
            var shape = new TouchControlShape(shapeRect);

            var sprite = mark == LanternMark.Door ? null : th.Mark(mark);
            if (label != null)
            {
                label.enabled = sprite == null;
                label.fontSize = 16f;
                label.alignment = TextAlignmentOptions.Center;
                UiKit.Stretch(label.rectTransform);
            }
            float iconSize = mark == LanternMark.Jump ? 59f : 43f;
            var icon = UiKit.Picture(rect, "Touch symbol", sprite, Vector2.one * iconSize);
            UiKit.Place(icon.rectTransform, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.zero, Vector2.one * iconSize);
            icon.enabled = sprite != null;
            var accent = mark == LanternMark.Ward ? th.teal : mark == LanternMark.Veil ? th.violet : th.goldBright;
            var face = rect.gameObject.AddComponent<LanternTouchFace>();
            face.Initialize(shape, icon, label, th, accent);
            return face;
        }

        void RefreshDashControl()
        {
            if (_dashButton == null || _dashPad == null) return;
            bool showButton = _useDashButton && _hasSwift;
            if (_dashButton.activeSelf != showButton) _dashButton.SetActive(showButton);
            bool useSwipe = !showButton;
            if (_dashPad.gameObject.activeSelf == useSwipe) return;
            _dashPad.gameObject.SetActive(useSwipe);
        }

        /// <summary>Shows skill buttons only once the corresponding skill is learned.</summary>
        public void SetSkills(bool hasVeil, bool hasBolt, bool hasSwift)
        {
            if (veil != null && veil.activeSelf != hasVeil) veil.SetActive(hasVeil);
            if (bolt != null && bolt.activeSelf != hasBolt) bolt.SetActive(hasBolt);
            if (_hasSwift == hasSwift) return;
            _hasSwift = hasSwift;
            RefreshDashControl();
            UpdateStartupNote();
        }

        public void SetPlaying(bool playing, bool nearDoor)
        {
            if (door != null && door.activeSelf != nearDoor) door.SetActive(nearDoor);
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
