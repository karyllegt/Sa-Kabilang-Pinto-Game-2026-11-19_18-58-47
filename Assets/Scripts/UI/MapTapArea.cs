using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Skp.UI
{
    /// <summary>Forwards taps and horizontal drags on the map in screen pixels.</summary>
    public class MapTapArea : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public event Action<Vector2> Tapped;
        public event Action<float> Dragged;

        int? _dragPointer;
        float _lastX;

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left && !_dragPointer.HasValue)
                Tapped?.Invoke(e.position);
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            // The tap and drag share a target. A finger released over it must not also tap a node.
            e.eligibleForClick = false;
            var movement = e.position - e.pressPosition;
            if (_dragPointer.HasValue || Mathf.Abs(movement.x) <= Mathf.Abs(movement.y)) return;
            _dragPointer = e.pointerId;
            _lastX = e.pressPosition.x;
            OnDrag(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (_dragPointer != e.pointerId) return;
            float delta = e.position.x - _lastX;
            _lastX = e.position.x;
            if (delta != 0) Dragged?.Invoke(delta);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (_dragPointer == e.pointerId) _dragPointer = null;
        }

        void OnDisable() => _dragPointer = null;
    }
}
