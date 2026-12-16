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

        /// <summary>
        /// 픽셀 폰트 라벨. outline이면 폰트 픽셀 1칸(크기/11) 만큼 아래-오른쪽 그림자를 둔다
        /// (Outline 효과는 반 픽셀 번짐이 생겨 쓰지 않는다).
        /// </summary>
        public static Text Label(Transform parent, string name, string content, int size, Color color, TextAnchor align = TextAnchor.MiddleCenter, bool outline = true)
        {
            var t = UIFactory.Text(parent, name, content, size, color, align);
            if (outline) PixelShadow(t);
            return t;
        }

        /// <summary>글자 크기에 맞춘 픽셀 그림자 (폰트 1픽셀 = size/11 단위).</summary>
        public static Shadow PixelShadow(Text t, float alpha = 0.9f)
        {
            float d = Mathf.Max(2f, Mathf.Round(t.fontSize / 11f));
            var s = t.gameObject.GetComponent<Shadow>() ?? t.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0f, 0f, 0f, alpha);
            s.effectDistance = new Vector2(d, -d);
            return s;
        }

        /// <summary>픽셀 패널 (9-slice, 테두리 3텍셀 = 18단위). border.a == 0이면 검은 외곽선만.</summary>
        public static Image Panel(Transform parent, string name, Color color, Color border)
        {
            var img = UIFactory.Image(parent, name, Color.white, HudArt.Panel(color, border), false);
            img.type = Image.Type.Sliced;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>
        /// 픽셀 아이콘. size는 표시 크기(캔버스 단위)인데, 픽셀이 고르도록
        /// 원본 텍셀 × 6 × 정수배 중 size에 가장 가까운 값으로 맞춘다 (HudUI 배치 함수가 sizeDelta를 덮어쓰면 그대로 따른다).
        /// </summary>
        public static Image Icon(Transform parent, string name, Sprite sprite, Color color)
        {
            var img = UIFactory.PixelImage(parent, name, sprite, 1, color);
            img.preserveAspect = true;
            return img;
        }

        /// <summary>
        /// UIFactory.Button으로 만든 버튼을 픽셀 스타일로 바꾼다: 배경은 픽셀 패널, Outline 효과 제거, 라벨은 픽셀 그림자.
        /// 색 변화(호버/눌림/비활성)는 Button.colors 틴트가 그대로 맡는다.
        /// </summary>
        public static Button PixelButton(Button button, Color body, Color border)
        {
            var img = button.GetComponent<Image>();
            img.sprite = HudArt.Panel(body, border);
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            var outline = button.GetComponent<Outline>();
            if (outline != null) Object.DestroyImmediate(outline);
            var label = button.GetComponentInChildren<Text>();
            if (label != null)
            {
                label.fontStyle = FontStyle.Normal;
                PixelShadow(label);
            }
            return button;
        }

        /// <summary>작은 픽셀 알약 (테두리 1텍셀). 높이 24~36용.</summary>
        public static Image Pill(Transform parent, string name, Color color, Color border)
        {
            var img = UIFactory.Image(parent, name, Color.white, HudArt.Pill(color, border), false);
            img.type = Image.Type.Sliced;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>스프라이트 원본 크기 × 6 × scale (픽셀 정수배 크기).</summary>
        public static Vector2 PixelSize(Sprite sprite, int scale = 1) => sprite.rect.size * (SceneRig.PixelScale * scale);
    }

    /// <summary>
    /// HP 바 (픽셀): 굵은 칸으로 나뉜 채움 + 흰 잔상 바가 잠시 후 천천히 따라 내려온다.
    /// 높이 48 = 외곽 테두리 3텍셀 ×2 + 칸 4텍셀.
    /// </summary>
    public sealed class HudBar
    {
        public const float Height = 48f;
        const float Inset = 12f; // 패널 테두리 안쪽 (2텍셀)

        public RectTransform Root { get; }
        readonly Image fill, ghost;
        readonly Text label;
        readonly HudPop pop;
        float shown = 1f, ghostRatio = 1f, ghostHold;

        public HudBar(Transform parent, string name, Vector2 size, Color fillColor, int fontSize)
        {
            var bg = HudUI.Panel(parent, name, new Color(0.08f, 0.02f, 0.03f, 1f), new Color(0.3f, 0.22f, 0.12f, 1f));
            Root = bg.rectTransform;
            Root.sizeDelta = size;
            pop = bg.gameObject.AddComponent<HudPop>();

            ghost = UIFactory.Image(Root, "Ghost", new Color(1f, 0.95f, 0.9f, 0.9f), HudArt.BarSegment, false);
            ghost.type = Image.Type.Tiled;
            ghost.raycastTarget = false;
            fill = UIFactory.Image(Root, "Fill", fillColor, HudArt.BarSegment, false);
            fill.type = Image.Type.Tiled;
            fill.raycastTarget = false;

            label = HudUI.Label(Root, "Label", "", fontSize, Theme.Text);
            UIFactory.Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(0f, 2f);
            Apply(fill, 1f);
            Apply(ghost, 1f);
        }

        public void Set(int cur, int max, bool instant = false)
        {
            float r = max > 0 ? Mathf.Clamp01((float)cur / max) : 0f;
            label.text = $"{cur} / {max}";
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

        /// <summary>채움 너비를 6단위(아트 1픽셀) 격자에 맞춘다.</summary>
        void Apply(Image img, float r)
        {
            float inner = Root.sizeDelta.x - Inset * 2f;
            float w = Mathf.Round(inner * r / SceneRig.PixelScale) * SceneRig.PixelScale;
            img.enabled = w > 0f;
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.offsetMin = new Vector2(Inset, Inset);
            rt.offsetMax = new Vector2(Inset + w, -Inset);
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
