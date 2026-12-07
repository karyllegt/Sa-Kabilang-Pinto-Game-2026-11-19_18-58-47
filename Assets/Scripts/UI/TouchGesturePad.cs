using UnityEngine;
using UnityEngine.EventSystems;

namespace Skp.UI
{
    /// <summary>Tracks just the finger that began in this pad, including drags outside its bounds.</summary>
    public sealed class TouchGesturePad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IInitializePotentialDragHandler, IDragHandler
    {
        const float MoveDeadZone = 14f;
        const float SwipeDistance = 34f;
        const float SwipeSeconds = 0.5f;

        internal bool Swipe { get; set; }
        public int MoveDirection { get; private set; }

        int? _pointer;
        int _queuedDash;
        Vector2 _origin;
        float _began;
        bool _swiped;

        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;

        public void OnPointerDown(PointerEventData e)
        {
            if (_pointer.HasValue || e.button != PointerEventData.InputButton.Left || !TryLocal(e, out _origin)) return;
            _pointer = e.pointerId;
            _began = Time.unscaledTime;
            _swiped = false;
        }

        public void OnDrag(PointerEventData e)
        {
            if (_pointer != e.pointerId || !TryLocal(e, out var point)) return;
            var delta = point - _origin;
            if (!Swipe)
                MoveDirection = Mathf.Abs(delta.x) < MoveDeadZone ? 0 : delta.x > 0f ? 1 : -1;
            else if (!_swiped && Time.unscaledTime - _began <= SwipeSeconds &&
                Mathf.Abs(delta.x) >= SwipeDistance && Mathf.Abs(delta.x) > Mathf.Abs(delta.y))
            {
                _queuedDash = delta.x > 0f ? 1 : -1;
                _swiped = true;
            }
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (_pointer != e.pointerId) return;
            if (Swipe) OnDrag(e);
            _pointer = null;
            MoveDirection = 0;
        }

        public int TakeDashDirection()
        {
            int direction = _queuedDash;
            _queuedDash = 0;
            return direction;
        }

        internal void ResetGesture()
        {
            _pointer = null;
            _queuedDash = MoveDirection = 0;
        }

        void OnDisable() => ResetGesture();
        void OnApplicationFocus(bool focused) { if (!focused) ResetGesture(); }
        void OnApplicationPause(bool paused) { if (paused) ResetGesture(); }

        bool TryLocal(PointerEventData e, out Vector2 point) =>
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.position,
                e.pressEventCamera, out point);
    }
}
