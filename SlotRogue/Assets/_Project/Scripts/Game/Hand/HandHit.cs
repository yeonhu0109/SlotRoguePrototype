using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SlotRogue.Game
{
    /// <summary>
    /// 카드 슬롯의 투명 입력 영역 (Hand.prefab의 Hits/Hit0~7). 카드 그림은 호버로 떠오르고 회전하므로 입력은
    /// 고정된 슬롯 영역에서 받아 깜빡임(호버 들락날락)을 막는다. 위치·크기는 HandModule이 매 프레임 정한다.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class HandHit : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        [NonSerialized] public HandCard Card;
        public Action<HandCard, PointerEventData.InputButton> Clicked;

        public bool IsOver { get; private set; }
        public RectTransform Rect => (RectTransform)transform;

        public void OnPointerEnter(PointerEventData eventData) => IsOver = true;
        public void OnPointerExit(PointerEventData eventData) => IsOver = false;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (Card != null) Clicked?.Invoke(Card, eventData.button);
        }

        void OnDisable() => IsOver = false;
    }
}
