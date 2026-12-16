using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.Game
{
    /// <summary>
    /// 손패 연출용 2D 효과 (빛 번짐, 별, 불티, 떠오르는 글자, 빛 훑기). Hand.prefab의 Fx 자식에 있고,
    /// 비활성 템플릿(Glow/Star/Sweep/Text)을 복제해 <see cref="Bind"/>로 받은 레이어(Stage.FxLayer)에 잠깐 띄운 뒤 지운다.
    /// 위치는 캔버스 월드 좌표(RectTransform.position)로 받는다.
    /// </summary>
    public sealed class HandFx : MonoBehaviour
    {
        [Header("템플릿 (비활성 자식)")]
        [Tooltip("SoftGlow 원 (빛 번짐·불티)")]
        [SerializeField] Image glowTemplate;
        [Tooltip("픽셀 별 7×7")]
        [SerializeField] Image starTemplate;
        [Tooltip("가운데가 밝은 세로 띠 (잭팟 훑기)")]
        [SerializeField] Image sweepTemplate;
        [Tooltip("떠오르는 글자: CanvasGroup + 자식 Icon(Image) + Label(HudLabel)")]
        [SerializeField] CanvasGroup textTemplate;
        [SerializeField] Image textIcon;

        RectTransform layer;
        readonly List<GameObject> live = new List<GameObject>();

        /// <summary>효과를 띄울 레이어 (없으면 자기 부모).</summary>
        public void Bind(RectTransform fxLayer) => layer = fxLayer;

        RectTransform Layer => layer != null ? layer : (RectTransform)transform.parent;

        public void Clear()
        {
            StopAllCoroutines();
            foreach (var go in live)
                if (go != null) Destroy(go);
            live.Clear();
        }

        /// <summary>원형 빛이 size0 → size1로 커지며 사라진다.</summary>
        public void Glow(Vector3 worldPos, Color color, float size0, float size1, float duration, float alpha = 1f)
        {
            var img = Make(glowTemplate, color, worldPos, Vector2.one * size0);
            StartCoroutine(Run(img.gameObject, duration, t =>
            {
                float s = Mathf.Lerp(size0, size1, Ease.OutCubic(t));
                img.rectTransform.sizeDelta = new Vector2(s, s);
                img.color = new Color(color.r, color.g, color.b, alpha * (1f - t) * (1f - t));
            }));
        }

        /// <summary>별 여러 개가 사방으로 튀며 반짝이고 사라진다.</summary>
        public void Stars(Vector3 worldPos, Color color, int count, float radius, float duration)
        {
            for (int i = 0; i < count; i++)
            {
                float a = (i + UnityEngine.Random.Range(-0.3f, 0.3f)) / count * Mathf.PI * 2f;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float dist = radius * UnityEngine.Random.Range(0.6f, 1.1f);
                const float sz = 42f; // 픽셀 별 7텍셀 × 6단위
                var img = Make(starTemplate, color, worldPos, new Vector2(sz, sz));
                var start = img.rectTransform.anchoredPosition;
                StartCoroutine(Run(img.gameObject, duration * UnityEngine.Random.Range(0.8f, 1f), t =>
                {
                    img.rectTransform.anchoredPosition = start + dir * dist * Ease.OutCubic(t);
                    float pop = t < 0.2f ? t / 0.2f : 1f - (t - 0.2f) / 0.8f;
                    img.rectTransform.localScale = Vector3.one * Mathf.Max(0.05f, pop);
                    img.color = new Color(color.r, color.g, color.b, Mathf.Clamp01(pop * 1.4f));
                }));
            }
        }

        /// <summary>불티: area 안에서 생겨 위로 날리며 꺼진다.</summary>
        public void Embers(Vector3 worldPos, Vector2 area, int count, float duration)
        {
            for (int i = 0; i < count; i++)
            {
                var offset = new Vector2(UnityEngine.Random.Range(-0.5f, 0.5f) * area.x, UnityEngine.Random.Range(-0.5f, 0.5f) * area.y);
                var vel = new Vector2(UnityEngine.Random.Range(-40f, 40f), UnityEngine.Random.Range(90f, 220f));
                float sz = Stage.PixelScale * UnityEngine.Random.Range(2, 5); // 6단위 격자 크기
                var col = Color.Lerp(new Color(1f, 0.75f, 0.25f), new Color(1f, 0.25f, 0.08f), UnityEngine.Random.value);
                var img = Make(glowTemplate, col, worldPos, new Vector2(sz, sz));
                var start = img.rectTransform.anchoredPosition + offset;
                float life = duration * UnityEngine.Random.Range(0.6f, 1f);
                StartCoroutine(Run(img.gameObject, life, t =>
                {
                    img.rectTransform.anchoredPosition = start + vel * t * life + new Vector2(Mathf.Sin(t * 9f + sz) * 6f, 0f);
                    img.color = new Color(col.r, col.g, col.b, (1f - t) * 0.95f);
                    img.rectTransform.localScale = Vector3.one * (1f - 0.6f * t);
                }));
            }
        }

        /// <summary>글자(+선택 아이콘)가 위로 떠오르며 사라진다.</summary>
        public void FloatText(Vector3 worldPos, string text, Color color, int fontSize, float rise, float duration, Sprite icon = null)
        {
            var group = Spawn(textTemplate);
            var root = (RectTransform)group.transform;
            root.position = worldPos;
            var label = group.GetComponentInChildren<HudLabel>(true);
            label.FontSize = fontSize;
            label.Text = text;
            label.Color = color;
            label.Rect.sizeDelta = new Vector2(240f, fontSize * 1.4f);
            var img = FindIcon(group);
            if (img != null)
            {
                img.gameObject.SetActive(icon != null);
                if (icon != null)
                {
                    // 픽셀 아이콘은 원본 텍셀 × 3단위 (반 배율, 글자 크기와 비슷하게)
                    img.sprite = icon;
                    img.rectTransform.sizeDelta = icon.rect.size * (Stage.PixelScale * 0.5f);
                    img.rectTransform.anchoredPosition = new Vector2(-fontSize * 2.2f, 0f);
                    label.Rect.anchoredPosition = new Vector2(fontSize * 0.6f, 0f);
                }
                else label.Rect.anchoredPosition = Vector2.zero;
            }
            var start = root.anchoredPosition;
            StartCoroutine(Run(root.gameObject, duration, t =>
            {
                root.anchoredPosition = start + new Vector2(0f, rise * Ease.OutCubic(t));
                float pop = t < 0.15f ? Ease.OutBack(t / 0.15f) : 1f;
                root.localScale = Vector3.one * Mathf.Max(0.01f, pop);
                group.alpha = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
            }));
        }

        Image FindIcon(CanvasGroup copy)
        {
            // 템플릿 안의 아이콘과 같은 이름의 자식
            if (textIcon == null) return null;
            var t = copy.transform.Find(textIcon.name);
            return t != null ? t.GetComponent<Image>() : null;
        }

        /// <summary>넓은 빛 띠가 from → to로 훑고 지나간다 (잭팟).</summary>
        public void Sweep(Vector3 fromWorld, Vector3 toWorld, Color color, Vector2 size, float duration)
        {
            var img = Make(sweepTemplate, color, fromWorld, size);
            var from = img.rectTransform.anchoredPosition;
            img.rectTransform.position = toWorld;
            var to = img.rectTransform.anchoredPosition;
            img.rectTransform.anchoredPosition = from;
            StartCoroutine(Run(img.gameObject, duration, t =>
            {
                img.rectTransform.anchoredPosition = Vector2.Lerp(from, to, Ease.InOutQuad(t));
                float a = Mathf.Sin(t * Mathf.PI);
                img.color = new Color(color.r, color.g, color.b, color.a * a);
            }));
        }

        Image Make(Image template, Color color, Vector3 worldPos, Vector2 size)
        {
            var img = Spawn(template);
            img.color = color;
            img.rectTransform.sizeDelta = size;
            img.rectTransform.position = worldPos;
            return img;
        }

        T Spawn<T>(T template) where T : Component
        {
            var copy = Instantiate(template, Layer, false);
            copy.gameObject.SetActive(true);
            var rt = (RectTransform)copy.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.localScale = Vector3.one;
            live.Add(copy.gameObject);
            return copy;
        }

        IEnumerator Run(GameObject go, float duration, Action<float> step)
        {
            float t = 0f;
            while (t < duration)
            {
                if (go == null) yield break;
                step(t / duration);
                yield return null;
                t += Time.deltaTime;
            }
            if (go != null)
            {
                live.Remove(go);
                Destroy(go);
            }
        }
    }
}
