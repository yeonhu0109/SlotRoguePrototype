using System;
using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.View
{
    /// <summary>uGUI 오브젝트를 코드로 만드는 헬퍼. 좌표는 캔버스 기준 해상도(1920×1080) 단위.</summary>
    public static class UIFactory
    {
        public static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        /// <summary>앵커·피벗을 한 점(anchor)에 두고 위치/크기를 지정한다. 예: anchor (0.5, 0) = 화면 하단 중앙.</summary>
        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image Image(Transform parent, string name, Color color, Sprite sprite = null, bool sliced = true)
        {
            var rt = Rect(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite != null ? sprite : ProceduralArt.RoundedRect;
            img.type = sliced && img.sprite == ProceduralArt.RoundedRect ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            img.color = color;
            return img;
        }

        /// <summary>
        /// 픽셀 스프라이트를 원래 크기(아트 1픽셀 = <see cref="SceneRig.PixelScale"/>단위, × scale)로 놓는다.
        /// scale은 정수로 쓸 것 (픽셀 크기가 화면 전체에서 같아야 한다).
        /// </summary>
        public static Image PixelImage(Transform parent, string name, Sprite sprite, int scale = 1, Color? color = null)
        {
            var img = Image(parent, name, color ?? Color.white, sprite, false);
            img.raycastTarget = false;
            if (sprite != null)
                img.rectTransform.sizeDelta = sprite.rect.size * (SceneRig.PixelScale * scale);
            return img;
        }

        public static Text Text(Transform parent, string name, string content, int size, Color color,
            TextAnchor align = TextAnchor.MiddleCenter)
        {
            var rt = Rect(parent, name);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Theme.Font;
            t.text = content;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>배경 이미지 + 라벨 버튼. 반환된 Button의 라벨은 GetComponentInChildren&lt;Text&gt;().</summary>
        public static Button Button(Transform parent, string name, string label, Action onClick, int fontSize = 30)
        {
            var bg = Image(parent, name, new Color(0.16f, 0.12f, 0.1f));
            var button = bg.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.25f, 1.15f, 1f);
            colors.pressedColor = new Color(0.8f, 0.75f, 0.7f);
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.7f);
            button.colors = colors;
            if (onClick != null) button.onClick.AddListener(() => onClick());

            var outline = bg.gameObject.AddComponent<Outline>();
            outline.effectColor = Theme.PanelBorder;
            outline.effectDistance = new Vector2(2f, -2f);

            var text = Text(bg.transform, "Label", label, fontSize, Theme.Text);
            Stretch(text.rectTransform);
            return button;
        }
    }
}
