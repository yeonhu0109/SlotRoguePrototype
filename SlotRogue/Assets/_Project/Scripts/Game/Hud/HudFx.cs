using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.Game
{
    /// <summary>
    /// FxLayer의 HUD 피드백 (Prefabs/Hud/Fx.prefab, FxLayer에 꽉 차게): 떠오르는 숫자·글자, 턴 배너, 가장자리 비네트 플래시.
    /// 각 효과는 프리팹 안의 비활성 템플릿을 복제해 재생하고 끝나면 지운다. 좌표는 이 오브젝트(= FxLayer) 로컬, 중심 원점.
    /// </summary>
    public sealed class HudFx : MonoBehaviour
    {
        [Header("템플릿 (비활성 자식)")]
        [Tooltip("떠오르는 글자: HudLabel (가운데 앵커)")]
        [SerializeField] HudLabel floatTemplate;
        [Tooltip("배너: 픽셀 패널 + CanvasGroup + 자식 HudLabel")]
        [SerializeField] CanvasGroup bannerTemplate;
        [Tooltip("비네트: 화면 전체 Image (흰색, 틴트)")]
        [SerializeField] Image vignetteTemplate;

        readonly List<GameObject> live = new List<GameObject>();

        public RectTransform Rect => (RectTransform)transform;

        /// <summary>다른 UI 요소의 중심 → 이 레이어 로컬 좌표.</summary>
        public Vector2 LocalOf(RectTransform rt) => Rect.InverseTransformPoint(rt.TransformPoint(rt.rect.center));

        /// <summary>진행 중인 효과를 모두 지운다 (새 런).</summary>
        public void Clear()
        {
            StopAllCoroutines();
            foreach (var go in live)
                if (go != null) Destroy(go);
            live.Clear();
        }

        // ───────────── 떠오르는 글자 ─────────────

        /// <summary>글자가 위로 떠오르며 사라진다. punch면 처음 잠깐 popAmount만큼 크게(계단식).</summary>
        public void FloatText(string text, Color color, Vector2 pos, int size, float rise, float life, bool punch = false, float popAmount = 0.35f)
        {
            if (floatTemplate == null) return;
            StartCoroutine(FloatRoutine(text, color, pos, size, rise, life, punch, popAmount));
        }

        /// <summary>화면 중앙 큰 글자 (팝 → 유지 → 떠오르며 사라짐). wait초 만큼 Sequencer를 붙잡는다.</summary>
        public IEnumerator BigText(string text, Color color, int size, Vector2 pos, float wait, float life = 0.8f)
        {
            FloatText(text, color, pos, size, 40f, life, true, 0.6f);
            if (wait > 0f) yield return new WaitForSeconds(wait);
        }

        IEnumerator FloatRoutine(string text, Color color, Vector2 pos, int size, float rise, float life, bool punch, float popAmount)
        {
            size = PixelFontSize(size);
            var label = Spawn(floatTemplate);
            var rt = label.Rect;
            label.FontSize = size;
            label.Text = text;
            label.Color = color;
            // 픽셀 폰트용 굵은 그림자 (폰트 2픽셀)
            SetShadowOffset(label, Mathf.Max(3f, Mathf.Round(size / 11f) * 2f));
            rt.sizeDelta = new Vector2(600f, size * 1.4f);
            float elapsed = 0f;
            while (elapsed < life)
            {
                float k = elapsed / life;
                // 펀치는 계단식(1.0 / 1+pop)으로: 부드러운 확대는 픽셀 폰트를 뭉갠다
                float s = punch ? (k < 0.12f ? 1f + popAmount : 1f) : 1f;
                rt.localScale = Vector3.one * s;
                // 떠오르는 위치는 아트 1픽셀(6단위) 격자에 맞춘다
                float y = Mathf.Round(rise * Ease.OutCubic(k) / Stage.PixelScale) * Stage.PixelScale;
                rt.anchoredPosition = pos + new Vector2(0f, y);
                // 사라질 때도 알파를 4단계로 끊는다
                float a = k < 0.6f ? 1f : Mathf.Ceil((1f - (k - 0.6f) / 0.4f) * 4f) / 4f;
                label.Color = new Color(color.r, color.g, color.b, color.a * a);
                elapsed += Time.deltaTime;
                yield return null;
            }
            Despawn(label.gameObject);
        }

        static void SetShadowOffset(HudLabel label, float d)
        {
            // 템플릿 구조: Face / Shadow 두 자식이 꽉 차게 놓이고, Shadow만 (d, -d) 밀려 있다.
            var shadow = label.transform.Find("Shadow") as RectTransform;
            if (shadow == null) return;
            shadow.offsetMin = new Vector2(d, -d);
            shadow.offsetMax = new Vector2(d, -d);
        }

        /// <summary>큰 글자 크기를 Galmuri11이 또렷한 11의 배수로 맞춘다 (작은 글자는 그대로).</summary>
        static int PixelFontSize(int size) => size < 22 ? size : Mathf.Max(22, Mathf.RoundToInt(size / 11f) * 11);

        // ───────────── 배너 ─────────────

        public void Banner(string text, Color color)
        {
            if (bannerTemplate == null) return;
            StartCoroutine(BannerRoutine(text, color));
        }

        IEnumerator BannerRoutine(string text, Color color)
        {
            // 픽셀 패널 띠가 옆에서 미끄러져 들어와 잠시 머문 뒤 반대쪽으로 빠진다 (6단위 격자 이동)
            var group = Spawn(bannerTemplate);
            var rt = (RectTransform)group.transform;
            var label = group.GetComponentInChildren<HudLabel>(true);
            label.Text = text;
            label.Color = color;
            const float life = 1.0f;
            float elapsed = 0f;
            while (elapsed < life)
            {
                float k = elapsed / life;
                float x = k < 0.15f ? Mathf.Lerp(-240f, 0f, Ease.OutCubic(k / 0.15f))
                    : k > 0.75f ? Mathf.Lerp(0f, 240f, Ease.InCubic((k - 0.75f) / 0.25f)) : 0f;
                float a = k < 0.15f ? k / 0.15f : k > 0.75f ? 1f - (k - 0.75f) / 0.25f : 1f;
                group.alpha = Mathf.Ceil(a * 4f) / 4f;
                rt.anchoredPosition = new Vector2(Mathf.Round(x / Stage.PixelScale) * Stage.PixelScale, 150f);
                elapsed += Time.deltaTime;
                yield return null;
            }
            Despawn(group.gameObject);
        }

        // ───────────── 비네트 플래시 ─────────────

        /// <summary>가장자리 비네트 플래시 (끝나면 삭제).</summary>
        public void Flash(Color color, float peak, float duration)
        {
            if (vignetteTemplate == null) return;
            StartCoroutine(FlashRoutine(color, peak, duration));
        }

        IEnumerator FlashRoutine(Color color, float peak, float duration)
        {
            var img = Spawn(vignetteTemplate);
            img.color = new Color(color.r, color.g, color.b, 0f);
            float elapsed = 0f;
            while (elapsed < duration)
            {
                float k = elapsed / duration;
                float a = k < 0.12f ? k / 0.12f : 1f - (k - 0.12f) / 0.88f;
                img.color = new Color(color.r, color.g, color.b, peak * a);
                elapsed += Time.deltaTime;
                yield return null;
            }
            Despawn(img.gameObject);
        }

        // ───────────── 복제 ─────────────

        T Spawn<T>(T template) where T : Component
        {
            var copy = Instantiate(template, transform, false);
            copy.gameObject.SetActive(true);
            copy.transform.SetAsLastSibling();
            live.Add(copy.gameObject);
            return copy;
        }

        void Despawn(GameObject go)
        {
            live.Remove(go);
            if (go != null) Destroy(go);
        }
    }
}
