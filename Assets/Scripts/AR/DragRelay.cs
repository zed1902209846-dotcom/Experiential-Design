using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SolarSystemAR
{
    /// 把点按和拖动事件转给代码里的回调，运行时搭建的 UI 不需要为每种手势单独写组件。
    public class DragRelay : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public Action<PointerEventData> Clicked, Began, Dragged, Ended;

        public void OnPointerClick(PointerEventData eventData)
        {
            // 拖动结束时不再算一次点按。
            if (!eventData.dragging) Clicked?.Invoke(eventData);
        }

        public void OnBeginDrag(PointerEventData eventData) => Began?.Invoke(eventData);
        public void OnDrag(PointerEventData eventData) => Dragged?.Invoke(eventData);
        public void OnEndDrag(PointerEventData eventData) => Ended?.Invoke(eventData);
    }
}
