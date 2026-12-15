using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.View
{
    /// <summary>
    /// 공용 FxLayer에 잠깐 띄우고 스스로 지우는 2D 효과들 (빛 번짐, 별, 불티, 떠오르는 글자).
    /// 위치는 캔버스 월드 좌표(RectTransform.position)로 받는다. 재생은 host 코루틴이라
    /// host.StopAllCoroutines() 뒤에는 Clear()로 남은 오브젝트를 지워야 한다.
    /// </summary>
    public sealed class HandFx
    {
        readonly MonoBehaviour host;
        readonly RectTransform layer;
        readonly List<GameObject> live = new List<GameObject>();

        public HandFx(MonoBehaviour host, RectTransform layer)
        {
            this.host = host;
            this.layer = layer;
        }

        public void Clear()
        {
            foreach (var go in live)
                if (go != null) UnityEngine.Object.Destroy(go);
            live.Clear();
        }

        /// <summary>원형 빛이 size0 → size1로 커지며 사라진다.</summary>
        public void Glow(Vector3 worldPos, Color color, float size0, float size1, float duration, float alpha = 1f)
        {
            var img = Make("FxGlow", ProceduralArt.SoftGlow, color, worldPos, Vector2.one * size0);
            host.StartCoroutine(Run(img.gameObject, duration, t =>
            {
                float s = Mathf.Lerp(size0, size1, Ease.OutCubic(t));
                img.rectTransform.sizeDelta = new Vector2(s, s);
                img.color = new Color(color.r, color.g, color.b, alpha * (1f - t) * (1f - t));
            }));
        }

        /// <summary>별 여러 개가 사방으로 튀며 반짝이고 사라진다.</summary>
        public void Stars(Vector3 worldPos, Color color, int count, float radius, float duration, float size = 26f)
        {
            for (int i = 0; i < count; i++)
            {
                float a = (i + UnityEngine.Random.Range(-0.3f, 0.3f)) / count * Mathf.PI * 2f;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float dist = radius * UnityEngine.Random.Range(0.6f, 1.1f);
                float sz = size * UnityEngine.Random.Range(0.7f, 1.2f);
                float spin = UnityEngine.Random.Range(-180f, 180f);
                var img = Make("FxStar", HandArt.Star, color, worldPos, new Vector2(sz, sz));
                var start = img.rectTransform.anchoredPosition;
                host.StartCoroutine(Run(img.gameObject, duration * UnityEngine.Random.Range(0.8f, 1f), t =>
                {
                    img.rectTransform.anchoredPosition = start + dir * dist * Ease.OutCubic(t);
                    img.rectTransform.localEulerAngles = new Vector3(0f, 0f, spin * t);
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
                float sz = UnityEngine.Random.Range(10f, 24f);
                var col = Color.Lerp(new Color(1f, 0.75f, 0.25f), new Color(1f, 0.25f, 0.08f), UnityEngine.Random.value);
                var img = Make("FxEmber", ProceduralArt.SoftGlow, col, worldPos, new Vector2(sz, sz));
                var start = img.rectTransform.anchoredPosition + offset;
                float life = duration * UnityEngine.Random.Range(0.6f, 1f);
                host.StartCoroutine(Run(img.gameObject, life, t =>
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
            var root = UIFactory.Rect(layer, "FxText");
            root.position = worldPos;
            live.Add(root.gameObject);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            var label = UIFactory.Text(root, "Label", text, fontSize, color);
            label.fontStyle = FontStyle.Bold;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.rectTransform.sizeDelta = new Vector2(240f, fontSize * 1.4f);
            var outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            outline.effectDistance = new Vector2(2f, -2f);
            if (icon != null)
            {
                var img = UIFactory.Image(root, "Icon", Color.white, icon, false);
                img.raycastTarget = false;
                img.rectTransform.sizeDelta = new Vector2(fontSize * 1.5f, fontSize * 1.5f);
                img.rectTransform.anchoredPosition = new Vector2(-fontSize * 2.2f, 0f);
                label.rectTransform.anchoredPosition = new Vector2(fontSize * 0.6f, 0f);
            }
            var start = root.anchoredPosition;
            host.StartCoroutine(Run(root.gameObject, duration, t =>
            {
                root.anchoredPosition = start + new Vector2(0f, rise * Ease.OutCubic(t));
                float pop = t < 0.15f ? Ease.OutBack(t / 0.15f) : 1f;
                root.localScale = Vector3.one * Mathf.Max(0.01f, pop);
                group.alpha = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
            }));
        }

        /// <summary>넓은 빛 띠가 from → to로 훑고 지나간다 (잭팟).</summary>
        public void Sweep(Vector3 fromWorld, Vector3 toWorld, Color color, Vector2 size, float duration)
        {
            var img = Make("FxSweep", HandArt.Stripe, color, fromWorld, size);
            img.rectTransform.localEulerAngles = new Vector3(0f, 0f, -18f);
            var from = img.rectTransform.anchoredPosition;
            img.rectTransform.position = toWorld;
            var to = img.rectTransform.anchoredPosition;
            img.rectTransform.anchoredPosition = from;
            host.StartCoroutine(Run(img.gameObject, duration, t =>
            {
                img.rectTransform.anchoredPosition = Vector2.Lerp(from, to, Ease.InOutQuad(t));
                float a = Mathf.Sin(t * Mathf.PI);
                img.color = new Color(color.r, color.g, color.b, color.a * a);
            }));
        }

        Image Make(string name, Sprite sprite, Color color, Vector3 worldPos, Vector2 size)
        {
            var img = UIFactory.Image(layer, name, color, sprite, false);
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = size;
            img.rectTransform.position = worldPos;
            live.Add(img.gameObject);
            return img;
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
                UnityEngine.Object.Destroy(go);
            }
        }
    }
}
