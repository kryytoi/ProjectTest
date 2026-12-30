using UnityEngine;
using UnityEngine.EventSystems;

namespace ProjectTest.Gameplay
{
    public sealed class MapPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler
    {
        IslandMapOverlay map;
        int? finger;
        float deadline;
        Vector2 start;
        public void Bind(IslandMapOverlay overlay) => map=overlay;

        public void OnPointerDown(PointerEventData e)
        {
            if (finger.HasValue || e.button!=PointerEventData.InputButton.Left) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform,
                e.position,e.pressEventCamera,out start)) return;
            finger=e.pointerId;
            deadline=Time.unscaledTime+.42f;
        }

        public void OnDrag(PointerEventData e)
        {
            if (finger!=e.pointerId) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform,
                e.position,e.pressEventCamera,out var point) || (point-start).sqrMagnitude>15*15)
                finger=null;
        }

        void Update()
        {
            if (!finger.HasValue || Time.unscaledTime<deadline) return;
            finger=null;
            map.Mark(start);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if(finger==e.pointerId) finger=null;
        }
        void OnDisable() => finger=null;
        void OnApplicationFocus(bool focused) { if (!focused) finger=null; }
    }
}