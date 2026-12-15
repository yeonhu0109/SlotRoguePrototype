using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SlotRogue.View
{
    /// <summary>
    /// 화면 우측(x 1560~1900, y 320~760) 스핀/리롤/정산 버튼 패널.
    /// 지금 가능한 주 행동 버튼은 금색 테두리 + 맥동 글로우로 강조한다.
    /// </summary>
    sealed class SlotControlPanel
    {
        public const int SpinIndex = 0, RerollIndex = 1, CollectIndex = 2;

        sealed class Entry
        {
            public Button Button;
            public RectTransform Rect;
            public Image Glow;
            public Outline Outline;
            public Text Label, Sub;
        }

        readonly Entry[] entries = new Entry[3];
        readonly Text status;
        readonly RectTransform root;

        public SlotControlPanel(RectTransform layer, Action spin, Action reroll, Action collect)
        {
            root = UIFactory.Rect(layer, "SlotControls");
            UIFactory.Place(root, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 320f), new Vector2(340f, 440f));

            var bg = UIFactory.Image(root, "Panel", new Color(0.045f, 0.03f, 0.035f, 0.82f));
            UIFactory.Stretch(bg.rectTransform);
            bg.raycastTarget = false;
            var border = bg.gameObject.AddComponent<Outline>();
            border.effectColor = new Color(0.45f, 0.33f, 0.16f, 0.9f);
            border.effectDistance = new Vector2(2f, -2f);

            var title = UIFactory.Text(root, "Title", "SLOT", 22, new Color(0.85f, 0.65f, 0.28f));
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(300f, 28f));
            title.fontStyle = FontStyle.Bold;

            status = UIFactory.Text(root, "Status", "", 20, Theme.TextDim);
            UIFactory.Place(status.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(320f, 28f));

            entries[SpinIndex] = MakeButton("Spin", "스핀", "Space", -76f, 112f, new Color(0.5f, 0.07f, 0.08f), spin);
            entries[RerollIndex] = MakeButton("Reroll", "리롤", "R", -204f, 94f, new Color(0.17f, 0.15f, 0.2f), reroll);
            entries[CollectIndex] = MakeButton("Collect", "정산", "Space", -314f, 112f, new Color(0.06f, 0.26f, 0.19f), collect);
        }

        Entry MakeButton(string name, string label, string sub, float y, float height, Color color, Action onClick)
        {
            var e = new Entry();
            var glow = UIFactory.Image(root, name + "Glow", new Color(1f, 0.78f, 0.3f, 0f), ProceduralArt.SoftGlow, false);
            UIFactory.Place(glow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, y - height * 0.5f), new Vector2(340f, height + 70f));
            glow.raycastTarget = false;
            e.Glow = glow;

            e.Button = UIFactory.Button(root, name, label, () =>
            {
                EventSystem.current?.SetSelectedGameObject(null); // Space가 선택된 버튼을 다시 누르지 않도록
                onClick();
            }, 38);
            e.Button.navigation = new Navigation { mode = Navigation.Mode.None };
            e.Rect = (RectTransform)e.Button.transform;
            UIFactory.Place(e.Rect, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, y - height * 0.5f), new Vector2(300f, height));
            e.Button.GetComponent<Image>().color = color;
            e.Outline = e.Button.GetComponent<Outline>();

            e.Label = e.Button.GetComponentInChildren<Text>();
            e.Label.fontStyle = FontStyle.Bold;
            e.Label.rectTransform.offsetMin = new Vector2(0f, height * 0.3f);
            e.Label.rectTransform.offsetMax = new Vector2(0f, -4f);

            e.Sub = UIFactory.Text(e.Rect, "Sub", sub, 19, Theme.TextDim);
            e.Sub.rectTransform.anchorMin = new Vector2(0f, 0f);
            e.Sub.rectTransform.anchorMax = new Vector2(1f, 0f);
            e.Sub.rectTransform.pivot = new Vector2(0.5f, 0f);
            e.Sub.rectTransform.anchoredPosition = new Vector2(0f, 8f);
            e.Sub.rectTransform.sizeDelta = new Vector2(0f, height * 0.32f);
            return e;
        }

        /// <summary>enabled[i] = 버튼 활성, primary = 강조할 버튼 인덱스(-1 없음).</summary>
        public void Refresh(bool visible, bool canSpin, bool canReroll, bool canCollect, int primary,
            string rerollSub, string statusText, float time)
        {
            if (root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
            if (!visible) return;

            Set(SpinIndex, canSpin, primary == SpinIndex, time);
            Set(RerollIndex, canReroll, primary == RerollIndex, time);
            Set(CollectIndex, canCollect, primary == CollectIndex, time);
            if (entries[RerollIndex].Sub.text != rerollSub) entries[RerollIndex].Sub.text = rerollSub;
            if (status.text != statusText) status.text = statusText;
        }

        void Set(int index, bool enabled, bool primary, float time)
        {
            var e = entries[index];
            if (e.Button.interactable != enabled) e.Button.interactable = enabled;
            float pulse = 0.5f + 0.5f * Mathf.Sin(time * 5f);
            e.Glow.color = new Color(1f, 0.78f, 0.3f, primary ? 0.28f + 0.3f * pulse : 0f);
            e.Outline.effectColor = primary ? Color.Lerp(Theme.Brass, Theme.Gold, pulse) : Theme.PanelBorder;
            e.Outline.effectDistance = primary ? new Vector2(3f, -3f) : new Vector2(2f, -2f);
            float s = primary ? 1f + 0.025f * pulse : 1f;
            e.Rect.localScale = new Vector3(s, s, 1f);
            e.Label.color = enabled ? (primary ? new Color(1f, 0.93f, 0.75f) : Theme.Text) : new Color(0.5f, 0.47f, 0.45f);
            e.Sub.color = enabled ? Theme.TextDim : new Color(0.38f, 0.36f, 0.35f);
        }
    }
}
