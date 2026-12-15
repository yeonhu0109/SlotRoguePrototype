using System;
using System.Collections.Generic;
using UnityEngine;

namespace SlotRogue.View
{
    /// <summary>손패 전용 코드 생성 스프라이트 (전부 캐시). 흰색으로 그리고 Image.color로 틴트한다.</summary>
    public static class HandArt
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        /// <summary>라운드 사각형 테두리선 (9-slice). 카드 안쪽 장식선.</summary>
        public static Sprite OutlineRect => Cached("outline", () =>
        {
            var p = new Painter(64);
            p.Fill(q => Mathf.Abs(Sdf.Box(q, Vector2.zero, new Vector2(0.9f, 0.9f), 0.4f)) - 0.045f, Color.white);
            return Sprite.Create(p.ToTexture("HandOutline"), new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(22, 22, 22, 22));
        });

        /// <summary>원형 고리 (비용 배지 테두리).</summary>
        public static Sprite Ring => Cached("ring", () =>
        {
            var p = new Painter(128);
            p.Fill(q => Mathf.Abs(Sdf.Circle(q, Vector2.zero, 0.85f)) - 0.11f, Color.white);
            return ToSprite(p.ToTexture("HandRing"));
        });

        /// <summary>네 갈래 별 (반짝임).</summary>
        public static Sprite Star => Cached("star", () =>
        {
            var p = new Painter(64);
            p.Fill(q => Mathf.Min(Sdf.Rhombus(q, new Vector2(0.2f, 0.98f)), Sdf.Rhombus(q, new Vector2(0.98f, 0.2f))), Color.white);
            return ToSprite(p.ToTexture("HandStar"));
        });

        /// <summary>위가 불투명하고 아래로 사라지는 세로 그라데이션.</summary>
        public static Sprite FadeDown => Cached("fadeDown", () => Gradient("HandFadeDown", true));

        /// <summary>아래가 불투명하고 위로 사라지는 세로 그라데이션.</summary>
        public static Sprite FadeUp => Cached("fadeUp", () => Gradient("HandFadeUp", false));

        /// <summary>가운데만 밝은 세로 띠 (강화 카드 광택).</summary>
        public static Sprite Stripe => Cached("stripe", () =>
        {
            const int w = 64, h = 4;
            var tex = NewTexture(w, h, "HandStripe");
            var px = new Color[w * h];
            for (int x = 0; x < w; x++)
            {
                float d = (x + 0.5f) / w * 2f - 1f;
                float a = Mathf.Exp(-d * d * 9f);
                for (int y = 0; y < h; y++) px[y * w + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        });

        static Sprite Gradient(string name, bool opaqueTop)
        {
            const int w = 4, h = 64;
            var tex = NewTexture(w, h, name);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float t = (y + 0.5f) / h; // 0 = 아래, 1 = 위
                float a = Mathf.SmoothStep(0f, 1f, opaqueTop ? t : 1f - t);
                for (int x = 0; x < w; x++) px[y * w + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        static Texture2D NewTexture(int w, int h, string name) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };

        static Sprite ToSprite(Texture2D tex) =>
            Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);

        static Sprite Cached(string key, Func<Sprite> make)
        {
            if (cache.TryGetValue(key, out var s) && s != null) return s;
            s = make();
            cache[key] = s;
            return s;
        }
    }
}
