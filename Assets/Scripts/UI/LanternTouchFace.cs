using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Skp.UI
{
    // Visual feedback for the existing Input System buttons. Pointer input still goes
    // directly to OnScreenButton, including taps while a cooldown is running.
    public sealed class LanternTouchFace : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        TouchControlShape _shape;
        Image _icon;
        TMP_Text _label;
        UiTheme _theme;
        Color _accent;
        Vector2 _iconSize;
        bool _available = true, _pressed;

        internal void UseIcon(Sprite icon)
        {
            if (icon == null) return;
            _icon.sprite = icon;
            _icon.enabled = true;
            if (_label != null) _label.enabled = false;
            Paint();
        }

        internal void Initialize(TouchControlShape shape, Image icon, TMP_Text label, UiTheme theme, Color accent)
        {
            _shape = shape;
            _icon = icon;
            _iconSize = icon.rectTransform.sizeDelta;
            _label = label;
            _theme = theme;
            _accent = accent;
            Paint();
        }

        internal void ScaleDetails(float scale)
        {
            _icon.rectTransform.sizeDelta = _iconSize * scale;
            if (_label != null) _label.fontSize = 16f * scale;
        }

        public void SetAvailable(bool available)
        {
            if (_available == available) return;
            _available = available;
            Paint();
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            _pressed = true;
            Paint();
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            _pressed = false;
            Paint();
        }

        void OnDisable()
        {
            _pressed = false;
            Paint();
        }

        void Paint()
        {
            if (_shape == null) return;
            var ink = _available ? _accent : _theme.textDisabled;
            var fill = _pressed && _available ? _theme.highlight : _theme.panel;
            bool showLabel = _label != null && _label.enabled;
            fill.a = _pressed && _available ? 0.95f : showLabel ? 1f : 0.88f;
            _shape.Paint(ink, fill);
            _icon.color = ink;
            if (_label != null) _label.color = _available ? _theme.text : _theme.textDisabled;
        }
    }
}
