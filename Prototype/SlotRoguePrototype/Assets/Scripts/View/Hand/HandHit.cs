using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SlotRogue.View
{
    /// <summary>
    /// 카드 슬롯의 투명 입력 영역. 카드 그림은 호버로 떠오르고 회전하므로 입력은
    /// 고정된 슬롯 영역에서 받아 깜빡임(호버 들락날락)을 막는다.
    /// </summary>
    public sealed class HandHit : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public HandCard Card;
        public bool IsOver { get; private set; }
        public Action<HandCard, PointerEventData.InputButton> Clicked;

        public RectTransform Rect { get; private set; }

        public static HandHit Create(Transform parent, int index)
        {
            var rt = UIFactory.Rect(parent, "Hit" + index);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0f);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0f);
            var hit = rt.gameObject.AddComponent<HandHit>();
            hit.Rect = rt;
            return hit;
        }

        public void OnPointerEnter(PointerEventData eventData) => IsOver = true;
        public void OnPointerExit(PointerEventData eventData) => IsOver = false;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (Card != null) Clicked?.Invoke(Card, eventData.button);
        }

        void OnDisable() => IsOver = false;
    }
}
