using System;
using System.Collections.Generic;
using UnityEngine;

namespace SlotRogue.View
{
    /// <summary>HUD 아이콘(의도/상태) — Painter/Sdf로 그린 스프라이트. 전부 캐시된다.</summary>
    public static class HudArt
    {
        const int Size = 128;
        const float OutlineWidth = 0.07f;
        static readonly Color Outline = new Color(0.04f, 0.03f, 0.04f, 1f);
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        /// <summary>공격 의도: 칼.</summary>
        public static Sprite Sword => Cached("sword", p =>
        {
            Func<Vector2, float> blade = q => Mathf.Min(
                Sdf.Segment(q, new Vector2(-0.3f, -0.3f), new Vector2(0.5f, 0.5f), 0.12f),
                Sdf.Triangle(q, new Vector2(0.38f, 0.62f), new Vector2(0.62f, 0.38f), new Vector2(0.82f, 0.82f)));
            Func<Vector2, float> guard = q => Sdf.Segment(q, new Vector2(-0.6f, -0.1f), new Vector2(-0.1f, -0.6f), 0.08f);
            Func<Vector2, float> handle = q => Mathf.Min(
                Sdf.Segment(q, new Vector2(-0.38f, -0.38f), new Vector2(-0.66f, -0.66f), 0.075f),
                Sdf.Circle(q, new Vector2(-0.74f, -0.74f), 0.11f));
            p.Fill(q => Mathf.Min(blade(q), Mathf.Min(guard(q), handle(q))) - OutlineWidth, Outline);
            p.Fill(blade, new Color(0.9f, 0.9f, 0.94f));
            p.Fill(q => Mathf.Max(blade(q), (q.x - q.y) * 0.7f), new Color(0.68f, 0.68f, 0.76f));
            p.Fill(q => Sdf.Segment(q, new Vector2(-0.15f, -0.15f), new Vector2(0.45f, 0.45f), 0.025f), new Color(0.75f, 0.1f, 0.12f, 0.9f));
            p.Fill(guard, new Color(0.85f, 0.65f, 0.28f));
            p.Fill(handle, new Color(0.42f, 0.1f, 0.1f));
        });

        /// <summary>방어 의도/배지: 방패.</summary>
        public static Sprite Shield => Cached("shield", p =>
        {
            Func<Vector2, float> shape = q => Mathf.Min(
                Sdf.Box(q, new Vector2(0f, 0.28f), new Vector2(0.66f, 0.5f), 0.14f),
                Sdf.Triangle(q, new Vector2(-0.66f, 0.1f), new Vector2(0.66f, 0.1f), new Vector2(0f, -0.9f)));
            p.Fill(q => shape(q) - OutlineWidth, Outline);
            p.Fill(shape, new Color(0.62f, 0.75f, 0.92f));
            p.Fill(q => shape(q) + 0.12f, new Color(0.3f, 0.45f, 0.68f));
            p.Fill(q => Mathf.Max(shape(q) + 0.12f, q.x), new Color(0.38f, 0.54f, 0.78f));
            p.Fill(q => Sdf.Segment(q, new Vector2(0f, 0.58f), new Vector2(0f, -0.55f), 0.05f), new Color(0.75f, 0.85f, 0.98f, 0.8f));
        });

        /// <summary>판돈 올리기: 칩 더미 + 위 화살표.</summary>
        public static Sprite StakeUp => Cached("stake", p =>
        {
            for (int i = 0; i < 3; i++)
            {
                float y = -0.62f + i * 0.26f;
                Func<Vector2, float> chip = q => Sdf.Box(q, new Vector2(-0.22f, y), new Vector2(0.5f, 0.12f), 0.1f);
                p.Fill(q => chip(q) - OutlineWidth, Outline);
                p.Fill(chip, i % 2 == 0 ? new Color(0.78f, 0.12f, 0.14f) : new Color(0.1f, 0.1f, 0.12f));
                for (int k = -1; k <= 1; k++)
                {
                    float x = -0.22f + k * 0.3f;
                    p.Fill(q => Sdf.Box(q, new Vector2(x, y), new Vector2(0.05f, 0.12f), 0f), new Color(0.95f, 0.92f, 0.85f));
                }
            }
            Func<Vector2, float> arrow = q => Mathf.Min(
                Sdf.Triangle(q, new Vector2(0.28f, 0.28f), new Vector2(0.88f, 0.28f), new Vector2(0.58f, 0.86f)),
                Sdf.Box(q, new Vector2(0.58f, -0.05f), new Vector2(0.12f, 0.36f), 0.02f));
            p.Fill(q => arrow(q) - OutlineWidth, Outline);
            p.Fill(arrow, new Color(1f, 0.8f, 0.32f));
        });

        /// <summary>소각: 불꽃.</summary>
        public static Sprite Flame => Cached("flame", p =>
        {
            Func<Vector2, float> outer = q => SmoothMin(
                Sdf.Circle(q, new Vector2(0f, -0.32f), 0.52f),
                Sdf.Triangle(q, new Vector2(-0.46f, -0.2f), new Vector2(0.46f, -0.2f), new Vector2(0.08f, 0.92f)), 0.15f);
            Func<Vector2, float> mid = q => SmoothMin(
                Sdf.Circle(q, new Vector2(0f, -0.42f), 0.36f),
                Sdf.Triangle(q, new Vector2(-0.3f, -0.36f), new Vector2(0.3f, -0.36f), new Vector2(-0.04f, 0.5f)), 0.12f);
            Func<Vector2, float> core = q => Sdf.Circle(q, new Vector2(0f, -0.5f), 0.2f);
            p.Fill(q => outer(q) - OutlineWidth, Outline);
            p.Fill(outer, new Color(0.92f, 0.28f, 0.08f));
            p.Fill(mid, new Color(1f, 0.62f, 0.15f));
            p.Fill(core, new Color(1f, 0.92f, 0.55f));
        });

        /// <summary>HP: 하트.</summary>
        public static Sprite Heart => Cached("heart", p =>
        {
            Func<Vector2, float> shape = q => SmoothMin(
                Mathf.Min(Sdf.Circle(q, new Vector2(-0.32f, 0.22f), 0.4f), Sdf.Circle(q, new Vector2(0.32f, 0.22f), 0.4f)),
                Sdf.Triangle(q, new Vector2(-0.7f, 0.1f), new Vector2(0.7f, 0.1f), new Vector2(0f, -0.8f)), 0.08f);
            p.Fill(q => shape(q) - OutlineWidth, Outline);
            p.Fill(shape, new Color(0.82f, 0.1f, 0.13f));
            p.Fill(q => Sdf.Circle(q, new Vector2(-0.36f, 0.32f), 0.14f), new Color(1f, 0.7f, 0.7f, 0.55f));
        });

        /// <summary>리롤 토큰: 동전 + 회전 화살표.</summary>
        public static Sprite Token => Cached("token", p =>
        {
            p.Fill(q => Sdf.Circle(q, Vector2.zero, 0.9f), Outline);
            p.Fill(q => Sdf.Circle(q, Vector2.zero, 0.83f), new Color(0.3f, 0.62f, 0.66f));
            p.Fill(q => Sdf.Circle(q, Vector2.zero, 0.7f), new Color(0.2f, 0.44f, 0.5f));
            Func<Vector2, float> ring = q => Mathf.Max(Mathf.Abs(Sdf.Circle(q, Vector2.zero, 0.42f)) - 0.09f,
                -Sdf.Box(q, new Vector2(0.4f, 0.4f), new Vector2(0.24f, 0.24f), 0f));
            p.Fill(ring, new Color(0.9f, 0.97f, 0.95f));
            p.Fill(q => Sdf.Triangle(q, new Vector2(0.24f, 0.05f), new Vector2(0.66f, 0.05f), new Vector2(0.45f, 0.32f)), new Color(0.9f, 0.97f, 0.95f));
        });

        /// <summary>AP 구슬 (회색조 — Image.color로 틴트).</summary>
        public static Sprite Orb => Cached("orb", p =>
        {
            p.Fill(q => Sdf.Circle(q, Vector2.zero, 0.92f), new Color(0.12f, 0.12f, 0.12f));
            p.Fill(q => Sdf.Circle(q, Vector2.zero, 0.82f), new Color(0.62f, 0.62f, 0.62f));
            p.Fill(q => Sdf.Circle(q, new Vector2(-0.1f, 0.1f), 0.62f), new Color(0.8f, 0.8f, 0.8f, 0.7f));
            p.Fill(q => Sdf.Circle(q, new Vector2(-0.18f, 0.18f), 0.4f), new Color(0.95f, 0.95f, 0.95f, 0.6f));
            p.Fill(q => Sdf.Circle(q, new Vector2(-0.3f, 0.36f), 0.15f), new Color(1f, 1f, 1f, 0.95f));
        });

        /// <summary>층 진행 마름모.</summary>
        public static Sprite Diamond => Cached("diamond", p =>
        {
            p.Fill(q => Sdf.Rhombus(q, new Vector2(0.62f, 0.9f)), Color.white);
        });

        /// <summary>무력화: 금지 표시(원 + 사선).</summary>
        public static Sprite Ban => Cached("ban", p =>
        {
            Func<Vector2, float> ring = q => Mathf.Abs(Sdf.Circle(q, Vector2.zero, 0.66f)) - 0.13f;
            Func<Vector2, float> bar = q => Sdf.Segment(q, new Vector2(-0.46f, 0.46f), new Vector2(0.46f, -0.46f), 0.12f);
            p.Fill(q => Mathf.Min(ring(q), bar(q)) - OutlineWidth, Outline);
            p.Fill(q => Mathf.Min(ring(q), bar(q)), new Color(0.38f, 0.88f, 0.95f));
        });

        /// <summary>가장자리가 불투명한 비네트 (흰색 — 틴트해서 사용).</summary>
        public static Sprite Vignette => CachedRaw("vignette", 128, (x, y) =>
        {
            float d = Mathf.Sqrt(x * x + y * y) / 1.2f;
            float a = Mathf.Clamp01((d - 0.42f) / 0.6f);
            return new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
        });

        /// <summary>가로로 길게 퍼지는 띠 (배너 배경).</summary>
        public static Sprite Band => CachedRaw("band", 64, (x, y) =>
        {
            float ax = 1f - Mathf.Clamp01((Mathf.Abs(x) - 0.4f) / 0.6f);
            float ay = 1f - Mathf.Clamp01((Mathf.Abs(y) - 0.5f) / 0.5f);
            return new Color(1f, 1f, 1f, ax * ax * ay);
        });

        // ───────────── 내부 ─────────────

        static float SmoothMin(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(b, a, h) - k * h * (1f - h);
        }

        static Sprite Cached(string key, Action<Painter> draw)
        {
            if (cache.TryGetValue(key, out var s) && s != null) return s;
            var p = new Painter(Size);
            draw(p);
            var tex = p.ToTexture("Hud_" + key);
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            cache[key] = s;
            return s;
        }

        /// <summary>f(x, y) — 좌표 [-1, 1] — 로 픽셀을 직접 계산하는 텍스처.</summary>
        static Sprite CachedRaw(string key, int n, Func<float, float, Color> f)
        {
            if (cache.TryGetValue(key, out var s) && s != null) return s;
            var tex = ProceduralArt.NewTexture(n, "Hud_" + key);
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                px[y * n + x] = f((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f);
            tex.SetPixels(px);
            tex.Apply(true);
            s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            cache[key] = s;
            return s;
        }
    }
}
