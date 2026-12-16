using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.Game
{
    /// <summary>
    /// HP 바 (픽셀): 굵은 칸으로 나뉜 채움 + 흰 잔상 바가 잠시 후 천천히 따라 내려온다.
    /// 높이 48 = 외곽 테두리 3텍셀 ×2 + 칸 4텍셀. 루트 = 패널 배경.
    /// </summary>
    public sealed class HudBar : MonoBehaviour
    {
        public const float Height = 48f;
        const float Inset = 12f; // 패널 테두리 안쪽 (2텍셀)

        [SerializeField] Image fill;
        [SerializeField] Image ghost;
        [SerializeField] HudLabel label;
        [SerializeField] HudPop pop;

        float shown = 1f, ghostRatio = 1f, ghostHold;

        public RectTransform Root => (RectTransform)transform;

        public void Set(int cur, int max, bool instant = false)
        {
            float r = max > 0 ? Mathf.Clamp01((float)cur / max) : 0f;
            label.Text = $"{cur} / {max}";
            if (Mathf.Approximately(r, shown) && !instant) return;
            if (instant || r > shown) ghostRatio = r;
            else { ghostHold = 0.3f; if (pop != null) pop.Pop(0.06f); }
            shown = r;
            Apply(fill, r);
            Apply(ghost, ghostRatio);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (ghostHold > 0f) { ghostHold -= dt; return; }
            if (Mathf.Approximately(ghostRatio, shown)) return;
            ghostRatio = Mathf.MoveTowards(ghostRatio, shown, dt * (0.25f + (ghostRatio - shown) * 2f));
            Apply(ghost, ghostRatio);
        }

        /// <summary>채움 너비를 6단위(아트 1픽셀) 격자에 맞춘다.</summary>
        void Apply(Image img, float r)
        {
            float inner = Root.rect.width - Inset * 2f;
            float w = Mathf.Round(inner * r / Stage.PixelScale) * Stage.PixelScale;
            img.enabled = w > 0f;
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.offsetMin = new Vector2(Inset, Inset);
            rt.offsetMax = new Vector2(Inset + w, -Inset);
        }
    }
}
