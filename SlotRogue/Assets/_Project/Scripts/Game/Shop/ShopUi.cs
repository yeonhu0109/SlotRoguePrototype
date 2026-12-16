using System.Collections;
using TMPro;
using UnityEngine;

namespace SlotRogue.Game
{
    /// <summary>
    /// 상점 화면 UI (ShopUi 프리팹 루트, Stage.OverlayLayer 아래): 조준점, 상단 배너(칩·승리 보상), 조준 툴팁, 조작 안내.
    /// 루트 CanvasGroup으로 통째로 보이기/숨기기. "-N 칩" 떠오르는 글씨는 <see cref="floatTemplate"/>을 복제한다.
    /// 프리팹에 보이는 문구는 편집용 미리보기 — 실행하면 ShopModule이 숨기고 채운다.
    /// </summary>
    public sealed class ShopUi : MonoBehaviour
    {
        [SerializeField] CanvasGroup group;
        [SerializeField] RectTransform crosshair;

        [Header("배너")]
        [SerializeField] TextMeshProUGUI bannerText;

        [Header("툴팁")]
        [SerializeField] RectTransform tooltip;
        [SerializeField] TextMeshProUGUI tipTitle;
        [SerializeField] TextMeshProUGUI tipDesc;
        [SerializeField] TextMeshProUGUI tipPrice;
        [SerializeField] TextMeshProUGUI tipAction;

        [Header("안내")]
        [SerializeField] TextMeshProUGUI hint;

        [Header("떠오르는 글씨 (비활성 원본, 글자 + 그림자)")]
        [SerializeField] RectTransform floatTemplate;
        [SerializeField] float floatRise = 120f;
        [SerializeField] float floatDuration = 1f;

        public bool Visible => group != null && group.alpha > 0f;

        public void SetVisible(bool on)
        {
            if (group != null)
            {
                group.alpha = on ? 1f : 0f;
                group.interactable = false;
                group.blocksRaycasts = false;
            }
            if (!on) HideTooltip();
        }

        public void SetBanner(string text)
        {
            if (bannerText != null) bannerText.text = text;
        }

        public void SetHint(string text)
        {
            if (hint != null) hint.text = text;
        }

        public void ShowTooltip(string title, string desc, string price, string action, Color actionColor)
        {
            if (tooltip == null) return;
            tooltip.gameObject.SetActive(true);
            tipTitle.text = title;
            tipDesc.text = desc;
            tipPrice.text = price;
            tipAction.text = action;
            tipAction.color = actionColor;
        }

        public void HideTooltip()
        {
            if (tooltip != null) tooltip.gameObject.SetActive(false);
        }

        /// <summary>parent(예: Stage.FxLayer) 가운데 조금 위에서 떠오르며 사라지는 글씨.</summary>
        public IEnumerator FloatText(string text, Color color, RectTransform parent)
        {
            if (floatTemplate == null) yield break;
            var rt = Instantiate(floatTemplate, parent != null ? parent : (RectTransform)transform, false);
            rt.gameObject.SetActive(true);
            var labels = rt.GetComponentsInChildren<TextMeshProUGUI>(true);
            var colors = new Color[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                labels[i].text = text;
                // 마지막(맨 위) 글자에만 색을 입히고, 나머지(그림자)는 원래 색 유지
                if (i == labels.Length - 1) labels[i].color = color;
                colors[i] = labels[i].color;
            }
            var start = floatTemplate.anchoredPosition;
            for (float t = 0f; t < floatDuration; t += Time.deltaTime)
            {
                float k = t / floatDuration;
                rt.anchoredPosition = start + new Vector2(0f, k * floatRise);
                for (int i = 0; i < labels.Length; i++)
                {
                    var c = colors[i];
                    c.a *= 1f - k * k;
                    labels[i].color = c;
                }
                yield return null;
            }
            Destroy(rt.gameObject);
        }
    }
}
