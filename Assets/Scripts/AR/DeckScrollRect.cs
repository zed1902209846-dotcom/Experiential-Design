using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SolarSystemAR
{
    /// 卡片里的上下滚动区：横向拖动不自己处理，转交给卡牌（用来切换星球）。
    public class DeckScrollRect : ScrollRect
    {
        public DragRelay Forward;
        private bool routing;

        public override void OnBeginDrag(PointerEventData eventData)
        {
            Vector2 moved = eventData.position - eventData.pressPosition;
            routing = Mathf.Abs(moved.x) > Mathf.Abs(moved.y);
            if (routing) Forward?.OnBeginDrag(eventData);
            else base.OnBeginDrag(eventData);
        }

        public override void OnDrag(PointerEventData eventData)
        {
            if (routing) Forward?.OnDrag(eventData);
            else base.OnDrag(eventData);
        }

        public override void OnEndDrag(PointerEventData eventData)
        {
            if (routing) Forward?.OnEndDrag(eventData);
            else base.OnEndDrag(eventData);
            routing = false;
        }
    }
}
