using UnityEngine;
using UnityEngine.EventSystems;

namespace LaoWu.Game
{
    /// <summary>On-screen touch/mouse joystick. Value is normalized to a unit disc.</summary>
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform knob;
        public float radius = 85f;

        public Vector2 Value { get; private set; }

        private int _pointerId = -1;

        public void OnPointerDown(PointerEventData e)
        {
            if (_pointerId != -1) return;
            _pointerId = e.pointerId;
            UpdateFrom(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != _pointerId) return;
            UpdateFrom(e);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != _pointerId) return;
            ResetState();
        }

        private void UpdateFrom(PointerEventData e)
        {
            var rt = (RectTransform)transform;
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out local)) return;

            Vector2 v = local / radius;
            if (v.magnitude > 1f) v = v.normalized;
            Value = v;
            if (knob != null) knob.anchoredPosition = v * radius;
        }

        private void ResetState()
        {
            _pointerId = -1;
            Value = Vector2.zero;
            if (knob != null) knob.anchoredPosition = Vector2.zero;
        }

        private void OnDisable()
        {
            ResetState();
        }
    }
}
