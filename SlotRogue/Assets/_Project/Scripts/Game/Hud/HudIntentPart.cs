using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.Game
{
    /// <summary>의도 아이콘 한 칸: 받침 패널 + 아이콘 (+ 무력화 표시) + 숫자.</summary>
    public sealed class HudIntentPart : MonoBehaviour
    {
        [SerializeField] Image plate;
        [SerializeField] Image icon;
        [SerializeField] Image ban;
        [SerializeField] HudLabel number;

        public RectTransform Rect => (RectTransform)transform;

        public void Show(Sprite plateSprite, Sprite iconSprite, bool banned, string num, Color numColor)
        {
            plate.sprite = plateSprite;
            icon.sprite = iconSprite;
            ban.gameObject.SetActive(banned);
            number.Text = num;
            number.Color = numColor;
        }
    }
}
