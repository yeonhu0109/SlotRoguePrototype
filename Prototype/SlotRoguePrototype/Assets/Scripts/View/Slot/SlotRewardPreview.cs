using System.Collections.Generic;
using SlotRogue.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.View
{
    /// <summary>
    /// 화면 우측, 슬롯 버튼 패널 바로 아래(x 1560~1900, y 150~312) "정산하면 받는 카드" 미리보기.
    /// 스핀/리롤 릴이 멈추면 표시, 정산·턴 시작 시 숨김. 미니 카드 테두리 색 = 슬롯의 해당 라인 하이라이트 색.
    /// </summary>
    sealed class SlotRewardPreview
    {
        const int MaxCards = SlotMachine.Rows;
        const float CardW = 100f, CardH = 104f, CardGap = 8f;
        static readonly Color OverflowRed = new Color(0.95f, 0.35f, 0.3f);

        sealed class MiniCard
        {
            public RectTransform Rect;
            public CanvasGroup Group;
            public Image Bg, Icon;
            public Outline Border;
            public Text Name, Desc, Overflow;
        }

        readonly RectTransform root;
        readonly CanvasGroup group;
        readonly Text title, footer, missText;
        readonly MiniCard[] cards = new MiniCard[MaxCards];
        float shownAt = -10f;
        bool visible;

        public SlotRewardPreview(RectTransform layer)
        {
            root = UIFactory.Rect(layer, "RewardPreview");
            UIFactory.Place(root, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 150f), new Vector2(340f, 162f));
            group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            var bg = UIFactory.Image(root, "Panel", new Color(0.045f, 0.03f, 0.035f, 0.86f));
            UIFactory.Stretch(bg.rectTransform);
            bg.raycastTarget = false;
            var border = bg.gameObject.AddComponent<Outline>();
            border.effectColor = new Color(0.45f, 0.33f, 0.16f, 0.9f);
            border.effectDistance = new Vector2(2f, -2f);

            title = UIFactory.Text(root, "Title", "정산하면 받는 카드", 18, new Color(0.85f, 0.65f, 0.28f));
            title.fontStyle = FontStyle.Bold;
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(320f, 24f));

            missText = UIFactory.Text(root, "Miss", "", 20, Theme.TextDim);
            UIFactory.Place(missText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(320f, 90f));

            float totalW = MaxCards * CardW + (MaxCards - 1) * CardGap;
            for (int i = 0; i < MaxCards; i++)
                cards[i] = MakeCard(i, -totalW * 0.5f + CardW * 0.5f + i * (CardW + CardGap));

            footer = UIFactory.Text(root, "Footer", "", 16, Theme.Text);
            footer.supportRichText = true;
            UIFactory.Place(footer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 3f), new Vector2(330f, 22f));

            SetVisible(false);
        }

        MiniCard MakeCard(int index, float x)
        {
            var c = new MiniCard();
            c.Bg = UIFactory.Image(root, "Card" + index, new Color(0.11f, 0.08f, 0.08f));
            c.Bg.raycastTarget = false;
            c.Rect = c.Bg.rectTransform;
            UIFactory.Place(c.Rect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, -30f), new Vector2(CardW, CardH));
            c.Group = c.Bg.gameObject.AddComponent<CanvasGroup>();
            c.Border = c.Bg.gameObject.AddComponent<Outline>();
            c.Border.effectDistance = new Vector2(2.5f, -2.5f);

            c.Icon = UIFactory.Image(c.Rect, "Icon", Color.white, null, false);
            c.Icon.raycastTarget = false;
            c.Icon.preserveAspect = true;
            UIFactory.Place(c.Icon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(40f, 40f));

            c.Name = UIFactory.Text(c.Rect, "Name", "", 15, Theme.Text);
            c.Name.fontStyle = FontStyle.Bold;
            c.Name.horizontalOverflow = HorizontalWrapMode.Overflow;
            UIFactory.Place(c.Name.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -45f), new Vector2(CardW - 6f, 20f));

            c.Desc = UIFactory.Text(c.Rect, "Desc", "", 12, Theme.TextDim, TextAnchor.UpperCenter);
            UIFactory.Place(c.Desc.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(CardW - 8f, 36f));

            c.Overflow = UIFactory.Text(c.Rect, "Overflow", "손패 가득\n→ 칩 +1", 15, OverflowRed);
            c.Overflow.fontStyle = FontStyle.Bold;
            var o = c.Overflow.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.9f);
            o.effectDistance = new Vector2(2f, -2f);
            UIFactory.Stretch(c.Overflow.rectTransform);
            return c;
        }

        /// <summary>미리보기 표시. lineColors[i] = preview.Lines[i]의 하이라이트 색.</summary>
        public void Show(CollectPreview preview, IReadOnlyList<Color> lineColors)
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
                var lineColor = lineColors[i];
                c.Rect.anchoredPosition = new Vector2(-totalW * 0.5f + CardW * 0.5f + i * (CardW + CardGap), -30f);
                c.Bg.color = Color.Lerp(new Color(0.1f, 0.07f, 0.07f), Theme.SymbolColor(def.Symbol), 0.18f);
                c.Border.effectColor = lineColor;
                c.Icon.sprite = ProceduralArt.SymbolIcon(def.Symbol);
                c.Name.text = def.Name;
                c.Name.color = def.Upgraded ? Theme.Gold : Theme.Text;
                c.Desc.text = $"AP {def.Cost} · {def.Description}";
                bool overflow = i >= preview.CardsThatFit;
                c.Overflow.gameObject.SetActive(overflow);
                c.Icon.color = new Color(1f, 1f, 1f, overflow ? 0.35f : 1f);
                c.Name.canvasRenderer.SetAlpha(overflow ? 0.35f : 1f);
                c.Desc.canvasRenderer.SetAlpha(overflow ? 0.35f : 1f);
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
            root.gameObject.SetActive(on);
        }

        /// <summary>등장 팝(패널 → 카드 순서). visibleInBattle=false면 강제로 숨김.</summary>
        public void Tick(bool visibleInBattle, float time)
        {
            if (!visibleInBattle) { if (root.gameObject.activeSelf) root.gameObject.SetActive(false); return; }
            if (root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
            if (!visible) return;

            float t = Mathf.Clamp01((time - shownAt) / 0.25f);
            group.alpha = t;
            float s = Mathf.Lerp(0.9f, 1f, Ease.OutBack(t));
            root.localScale = new Vector3(s, s, 1f);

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
