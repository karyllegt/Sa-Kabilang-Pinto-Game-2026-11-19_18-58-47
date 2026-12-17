using Skp.Player;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Skp.UI
{
    // Visual feedback for the existing Input System buttons. Pointer input still goes
    // directly to OnScreenButton, including taps while a cooldown is running.
    public sealed class LanternTouchFace : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, ICanvasRaycastFilter
    {
        Image _art, _cooldown;
        TMP_Text _remaining;
        bool _available = true, _pressed, _door;
        int _tenths;

        internal void Initialize(Image art, bool door)
        {
            _art = art;
            _door = door;
        }

        // The corners of neighboring button rectangles overlap in the diamond layout.
        public bool IsRaycastLocationValid(Vector2 point, Camera camera)
        {
            var rect = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, point, camera, out var local))
                return false;
            float radius = rect.rect.width * 0.5f;
            return (local - rect.rect.center).sqrMagnitude <= radius * radius;
        }

        internal void ScaleDetails(float scale)
        {
            if (_remaining != null) _remaining.fontSize = 29f * scale;
        }

        internal void AddCooldown()
        {
            _cooldown = UiKit.Fill(transform, "Cooldown", new Color32(145, 64, 21, 205));
            UiKit.Stretch(_cooldown.rectTransform, 2, 2, 2, 2);
            _cooldown.sprite = TouchControlShape.FillSprite;
            _cooldown.type = Image.Type.Filled;
            _cooldown.fillMethod = Image.FillMethod.Radial360;
            _cooldown.fillOrigin = (int)Image.Origin360.Top;
            _remaining = UiKit.Label(transform, "Remaining", "", 29f, Color.white, wrap: false);
            if (UiKit.Theme.displayFont != null) _remaining.font = UiKit.Theme.displayFont;
            _remaining.fontStyle = FontStyles.Bold;
            _remaining.lineSpacing = 0;
            UiKit.Stretch(_remaining.rectTransform);
            _cooldown.enabled = _remaining.enabled = false;
        }

        internal void SetCooldown(int ticks, int duration)
        {
            int tenths = Mathf.CeilToInt(ticks * 10f / PlayerSim.TickRate);
            if (tenths > 0) _cooldown.fillAmount = ticks / (float)Mathf.Max(1, duration);
            if (_tenths == tenths) return;
            _tenths = tenths;
            _cooldown.enabled = _remaining.enabled = tenths > 0;
            if (tenths > 0) _remaining.SetText("{0}.{1}", (float)(tenths / 10), tenths % 10);
            Paint();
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
            if (_art == null) return;
            float light = _pressed && _available ? 0.72f :
                _tenths > 0 ? 0.40f : _available || _door ? 1f : 0.52f;
            _art.color = new Color(light, light, light);
            _art.rectTransform.localScale = Vector3.one * (_pressed ? 0.93f : 1f);
        }
    }
}
