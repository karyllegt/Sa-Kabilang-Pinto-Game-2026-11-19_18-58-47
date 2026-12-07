using Skp.Save;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Skp.UI
{
    public sealed class TouchHudDrag : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        TouchHudEditor _editor;
        TouchHudButton _action;
        RectTransform _button, _surface;
        Vector2 _grabOffset;
        int? _pointer;

        internal void Bind(TouchHudEditor editor, TouchHudButton action, RectTransform button)
        {
            _editor = editor;
            _action = action;
            _button = button;
            _surface = (RectTransform)button.parent;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) _editor.SelectButton(_action);
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (_pointer.HasValue || e.button != PointerEventData.InputButton.Left ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(_surface, e.pressPosition, e.pressEventCamera, out var point)) return;
            _pointer = e.pointerId;
            _grabOffset = (Vector2)_button.localPosition - point;
            _editor.SelectButton(_action);
            _button.SetAsLastSibling();
        }

        public void OnDrag(PointerEventData e)
        {
            if (_pointer == e.pointerId && RectTransformUtility.ScreenPointToLocalPointInRectangle(_surface, e.position, e.pressEventCamera, out var point))
                _editor.Drag(_action, _button, point + _grabOffset);
        }

        public void OnEndDrag(PointerEventData e) { if (_pointer == e.pointerId) _pointer = null; }
        void OnDisable() => _pointer = null;
    }
}
