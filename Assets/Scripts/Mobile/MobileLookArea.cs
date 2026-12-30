using UnityEngine;
using UnityEngine.EventSystems;

namespace ProjectTest.Mobile
{
    /// <summary>Receives a swipe on the right half of the screen independently of the joystick.</summary>
    [DisallowMultipleComponent]
    public sealed class MobileLookArea : MonoBehaviour, IPointerDownHandler, IDragHandler,
        IPointerUpHandler, IInitializePotentialDragHandler
    {
        private const int NoPointer = int.MinValue;
        private int pointerId = NoPointer;
        private Vector2 previousPosition;
        private Vector2 pendingDelta;

        public void OnInitializePotentialDrag(PointerEventData eventData)
        {
            eventData.useDragThreshold = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!isActiveAndEnabled || Time.timeScale <= 0f || pointerId != NoPointer ||
                eventData.button != PointerEventData.InputButton.Left)
                return;

            pointerId = eventData.pointerId;
            previousPosition = eventData.position;
            pendingDelta = Vector2.zero;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != pointerId)
                return;

            pendingDelta += eventData.position - previousPosition;
            previousPosition = eventData.position;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId == pointerId)
                pointerId = NoPointer;
        }

        public Vector2 ConsumeDelta()
        {
            Vector2 delta = pendingDelta;
            pendingDelta = Vector2.zero;
            return delta;
        }

        public void ResetInput()
        {
            pointerId = NoPointer;
            pendingDelta = Vector2.zero;
        }

        private void Update()
        {
            if (Time.timeScale <= 0f)
                ResetInput();
        }

        private void OnDisable() => ResetInput();
        private void OnApplicationFocus(bool hasFocus) { if (!hasFocus) ResetInput(); }
        private void OnApplicationPause(bool paused) { if (paused) ResetInput(); }
    }
}
