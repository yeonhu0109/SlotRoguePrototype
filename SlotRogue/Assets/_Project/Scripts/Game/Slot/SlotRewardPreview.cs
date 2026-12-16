using System;
using System.Collections.Generic;
using SlotRogue.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.Game
{
    /// <summary>
    /// 화면 우측, 슬롯 버튼 패널 바로 아래(x 1560~1900, y 150~312) "정산하면 받는 카드" 미리보기 (SlotPanel 프리팹의 RewardPreview).
    /// 스핀/리롤 릴이 멈추면 표시, 정산·턴 시작 시 숨김. 미니 카드 테두리 색 = 슬롯의 해당 라인 하이라이트 색.
    /// </summary>
    public sealed class SlotRewardPreview : MonoBehaviour
    {
        public const int MaxCards = SlotMachine.Rows;
        public const float CardW = 100f, CardH = 104f, CardGap = 8f, CardY = -30f;

        [Serializable]
        public sealed class MiniCard
        {
            public RectTransform Rect;
            public CanvasGroup Group;
            public Image Bg;
            public Image Icon;
            public Outline Border;
            public TMP_Text Name;
            public TMP_Text Desc;
            [Tooltip("손패 초과 표시 (\"손패 가득 → 칩 +1\")")]
            public GameObject Overflow;
        }

        static readonly Color CardBase = new Color(0.1f, 0.07f, 0.07f);

        [SerializeField] CanvasGroup group;
        [SerializeField] TMP_Text title;
        [SerializeField] TMP_Text missText;
        [SerializeField] TMP_Text footer;
        [SerializeField] MiniCard[] cards = new MiniCard[MaxCards];

        float shownAt = -10f;
        bool visible;

        RectTransform Root => (RectTransform)transform;

        /// <summary>미리보기 표시. lineColors[i] = preview.Lines[i]의 하이라이트 색.</summary>
        public void Show(CollectPreview preview, IReadOnlyList<Color> lineColors, VisualCatalog catalog)
        {
            bool miss = preview.IsMiss;
            title.text = miss ? "정산하면 받는 카드" : $"정산하면 받는 카드 ({preview.Cards.Count}장)";
            missText.text = miss ? "<b>꽝</b> — 받을 카드 없음\n<size=16>리롤(R)로 다시 굴릴 수 있어요</size>" : "";

            int n = preview.Cards.Count;
            float totalW = n * CardW + Mathf.Max(0, n - 1) * CardGap;
            for (int i = 0; i < MaxCards; i++)
            {
                var c = cards[i];
                bool on = i < n;
                c.Rect.gameObject.SetActive(on);
                if (!on) continue;

                var def = preview.Cards[i];
                c.Rect.anchoredPosition = new Vector2(-totalW * 0.5f + CardW * 0.5f + i * (CardW + CardGap), CardY);
                var symbolColor = catalog != null ? catalog.SymbolColor(def.Symbol) : Theme.SymbolColor(def.Symbol);
                c.Bg.color = Color.Lerp(CardBase, symbolColor, 0.18f);
                c.Border.effectColor = lineColors[i];
                var icon = catalog != null ? catalog.SymbolIcon(def.Symbol) : null;
                c.Icon.sprite = icon;
                c.Icon.enabled = icon != null;
                c.Name.text = def.Name;
                c.Name.color = def.Upgraded ? Theme.Gold : Theme.Text;
                c.Desc.text = $"AP {def.Cost} · {def.Description}";
                bool overflow = i >= preview.CardsThatFit;
                c.Overflow.SetActive(overflow);
                c.Icon.color = new Color(1f, 1f, 1f, overflow ? 0.35f : 1f);
                c.Name.alpha = overflow ? 0.35f : 1f;
                c.Desc.alpha = overflow ? 0.35f : 1f;
            }

            var parts = new List<string>();
            if (preview.BonusChips > 0) parts.Add($"<color=#F2C25A>{preview.Lines.Count}라인 보너스 칩 +{preview.BonusChips}</color>");
            if (preview.OverflowCount > 0) parts.Add($"<color=#F2665A>초과 환전 칩 +{preview.OverflowCount}</color>");
            if (preview.Jackpot) parts.Add("<color=#FFD54A><b>★ 잭팟 발동!</b></color>");
            else if (preview.GaugeGain > 0) parts.Add($"잭팟 게이지 +{preview.GaugeGain}");
            footer.text = string.Join("  ·  ", parts);

            shownAt = Time.time;
            SetVisible(true);
        }

        public void Hide() => SetVisible(false);

        void SetVisible(bool on)
        {
            visible = on;
            gameObject.SetActive(on);
        }

        /// <summary>등장 팝(패널 → 카드 순서). visibleInBattle=false면 강제로 숨김.</summary>
        public void Tick(bool visibleInBattle, float time)
        {
            if (!visibleInBattle) { if (gameObject.activeSelf) gameObject.SetActive(false); return; }
            if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
            if (!visible) return;

            float t = Mathf.Clamp01((time - shownAt) / 0.25f);
            group.alpha = t;
            float s = Mathf.Lerp(0.9f, 1f, Ease.OutBack(t));
            Root.localScale = new Vector3(s, s, 1f);

            // 카드마다 살짝 늦게 튀어나오게
            for (int i = 0; i < MaxCards; i++)
            {
                var c = cards[i];
                if (!c.Rect.gameObject.activeSelf) continue;
                float ct = Mathf.Clamp01((time - shownAt - 0.06f * i) / 0.22f);
                c.Group.alpha = ct;
                float cs = Mathf.Lerp(0.6f, 1f, Ease.OutBack(ct));
                c.Rect.localScale = new Vector3(cs, cs, 1f);
            }
        }
    }
}
