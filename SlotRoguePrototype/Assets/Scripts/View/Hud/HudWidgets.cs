using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SlotRogue.View
{
    /// <summary>HUD 공용 위젯/헬퍼.</summary>
    public static class HudUI
    {
        /// <summary>앵커·피벗을 왼쪽 위로 두고 배치 (패널 내부 레이아웃용, y는 아래로 음수).</summary>
        public static RectTransform TopLeft(RectTransform rt, float x, float y, float w, float h) =>
            UIFactory.Place(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, h));

        public static RectTransform Center(RectTransform rt, float x, float y, float w, float h) =>
            UIFactory.Place(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(w, h));

        public static Text Label(Transform parent, string name, string content, int size, Color color, TextAnchor align = TextAnchor.MiddleCenter, bool outline = true)
        {
            var t = UIFactory.Text(parent, name, content, size, color, align);
            if (outline)
            {
                var o = t.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0f, 0f, 0f, 0.85f);
                o.effectDistance = new Vector2(1.5f, -1.5f);
            }
            return t;
        }

        public static Image Panel(Transform parent, string name, Color color, Color border)
        {
            var img = UIFactory.Image(parent, name, color);
            img.pixelsPerUnitMultiplier = 2f;
            img.raycastTarget = false;
            if (border.a > 0f)
            {
                var o = img.gameObject.AddComponent<Outline>();
                o.effectColor = border;
                o.effectDistance = new Vector2(1.5f, -1.5f);
            }
            return img;
        }

        public static Image Icon(Transform parent, string name, Sprite sprite, Color color)
        {
            var img = UIFactory.Image(parent, name, color, sprite, false);
            img.raycastTarget = false;
            img.preserveAspect = true;
            return img;
        }
    }

    /// <summary>HP 바: 채움은 즉시, 흰 잔상 바가 잠시 후 천천히 따라 내려온다.</summary>
    public sealed class HudBar
    {
        public RectTransform Root { get; }
        readonly Image fill, ghost;
        readonly Text label;
        readonly HudPop pop;
        float shown = 1f, ghostRatio = 1f, ghostHold;

        public HudBar(Transform parent, string name, Vector2 size, Color fillColor, int fontSize)
        {
            var bg = HudUI.Panel(parent, name, new Color(0.07f, 0.02f, 0.03f, 0.95f), new Color(0f, 0f, 0f, 0.9f));
            bg.pixelsPerUnitMultiplier = 3f;
            Root = bg.rectTransform;
            Root.sizeDelta = size;
            pop = bg.gameObject.AddComponent<HudPop>();

            ghost = UIFactory.Image(Root, "Ghost", new Color(1f, 0.95f, 0.9f, 0.85f));
            ghost.pixelsPerUnitMultiplier = 3f;
            ghost.raycastTarget = false;
            fill = UIFactory.Image(Root, "Fill", fillColor);
            fill.pixelsPerUnitMultiplier = 3f;
            fill.raycastTarget = false;
            var shine = UIFactory.Image(fill.rectTransform, "Shine", new Color(1f, 1f, 1f, 0.16f));
            shine.pixelsPerUnitMultiplier = 3f;
            shine.raycastTarget = false;
            shine.rectTransform.anchorMin = new Vector2(0f, 0.55f);
            shine.rectTransform.anchorMax = new Vector2(1f, 1f);
            shine.rectTransform.offsetMin = new Vector2(2f, 0f);
            shine.rectTransform.offsetMax = new Vector2(-2f, -2f);

            label = HudUI.Label(Root, "Label", "", fontSize, Theme.Text);
            UIFactory.Stretch(label.rectTransform);
            Apply(fill, 1f);
            Apply(ghost, 1f);
        }

        public void Set(int cur, int max, bool instant = false)
        {
            float r = max > 0 ? Mathf.Clamp01((float)cur / max) : 0f;
            label.text = $"<b>{cur}</b> / {max}";
            if (Mathf.Approximately(r, shown) && !instant) return;
            if (instant || r > shown) ghostRatio = r;
            else { ghostHold = 0.3f; pop.Pop(0.06f); }
            shown = r;
            Apply(fill, r);
            Apply(ghost, ghostRatio);
        }

        public void Tick(float dt)
        {
            if (ghostHold > 0f) { ghostHold -= dt; return; }
            if (Mathf.Approximately(ghostRatio, shown)) return;
            ghostRatio = Mathf.MoveTowards(ghostRatio, shown, dt * (0.25f + (ghostRatio - shown) * 2f));
            Apply(ghost, ghostRatio);
        }

        static void Apply(Image img, float r)
        {
            img.enabled = r > 0.005f;
            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(r, 1f);
            rt.offsetMin = new Vector2(3f, 3f);
            rt.offsetMax = new Vector2(-3f, -3f);
        }
    }

    /// <summary>아이콘 + 숫자 배지 (방어/판돈 등). 0이면 흐리게.</summary>
    public sealed class HudBadge
    {
        public RectTransform Root { get; }
        readonly Image icon;
        readonly Text text;
        readonly HudPop pop;
        readonly CanvasGroup group;
        int value = int.MinValue;

        public HudBadge(Transform parent, string name, Sprite sprite, float iconSize, int fontSize, Color textColor, bool textOnIcon)
        {
            Root = UIFactory.Rect(parent, name);
            group = Root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            pop = Root.gameObject.AddComponent<HudPop>();
            icon = HudUI.Icon(Root, "Icon", sprite, Color.white);
            text = HudUI.Label(Root, "Value", "", fontSize, textColor, textOnIcon ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft);
            if (textOnIcon)
            {
                Root.sizeDelta = new Vector2(iconSize, iconSize);
                UIFactory.Stretch(icon.rectTransform);
                UIFactory.Stretch(text.rectTransform);
                text.rectTransform.offsetMax = new Vector2(0f, 4f);
            }
            else
            {
                Root.sizeDelta = new Vector2(iconSize + 90f, iconSize);
                UIFactory.Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(iconSize, iconSize));
                UIFactory.Place(text.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(iconSize + 6f, 0f), new Vector2(90f, iconSize));
            }
        }

        public void Set(int v, string display = null, bool popIfChanged = true)
        {
            bool changed = v != value;
            value = v;
            text.text = display ?? v.ToString();
            group.alpha = v > 0 ? 1f : 0.28f;
            if (changed && popIfChanged && v > 0) pop.Pop(0.3f);
        }
    }

    /// <summary>스케일 펀치 (값 변화/등장 강조).</summary>
    public sealed class HudPop : MonoBehaviour
    {
        float t = 1f, amount;
        const float Duration = 0.32f;

        public void Pop(float strength = 0.25f)
        {
            amount = strength;
            t = 0f;
        }

        void Update()
        {
            if (t >= 1f) return;
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / Duration);
            float k = Mathf.Sin(t * Mathf.PI) * (1f - t * 0.4f);
            transform.localScale = Vector3.one * (1f + amount * k);
            if (t >= 1f) transform.localScale = Vector3.one;
        }
    }

    /// <summary>마우스를 올리면 살짝 커진다.</summary>
    public sealed class HudHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public float Scale = 1.05f;
        bool over;

        public void OnPointerEnter(PointerEventData eventData) => over = true;
        public void OnPointerExit(PointerEventData eventData) => over = false;

        void Update()
        {
            var sel = GetComponent<Selectable>();
            float target = over && (sel == null || sel.interactable) ? Scale : 1f;
            transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * target, Time.unscaledDeltaTime * 14f);
        }
    }
}
