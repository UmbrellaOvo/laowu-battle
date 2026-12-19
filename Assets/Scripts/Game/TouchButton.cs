using UnityEngine;
using UnityEngine.EventSystems;

namespace LaoWu.Game
{
    /// <summary>Hold-style on-screen button driven by pointer events (works with touch and mouse).</summary>
    public class TouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public bool Held { get; private set; }

        private int _pointerId = -1;

        public void OnPointerDown(PointerEventData e)
        {
            if (_pointerId != -1) return;
            _pointerId = e.pointerId;
            Held = true;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId == _pointerId) ResetState();
        }

        public void OnPointerExit(PointerEventData e)
        {
            if (e.pointerId == _pointerId) ResetState();
        }

        private void ResetState()
        {
            _pointerId = -1;
            Held = false;
        }

        private void OnDisable()
        {
            ResetState();
        }
    }
}
