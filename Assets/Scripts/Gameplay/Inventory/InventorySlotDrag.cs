using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ProjectTest.Gameplay
{
    public sealed class InventorySlotDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
    {
        public Action<PointerEventData> Begin, Drag, End, Drop;
        public void OnBeginDrag(PointerEventData e) { e.eligibleForClick = false; Begin?.Invoke(e); }
        public void OnDrag(PointerEventData e) => Drag?.Invoke(e);
        public void OnEndDrag(PointerEventData e) => End?.Invoke(e);
        public void OnDrop(PointerEventData e) => Drop?.Invoke(e);
    }
}
