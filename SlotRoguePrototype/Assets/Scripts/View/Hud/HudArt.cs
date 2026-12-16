using System;
using System.Collections.Generic;
using UnityEngine;

namespace SlotRogue.View
{
    /// <summary>
    /// HUD 픽셀 아트 — 아이콘(의도/상태), 패널 9-slice, 바 칸, 구슬 등. 전부 캐시된다.
    /// 전부 PPU <see cref="SceneRig.PixelPPU"/> 픽셀 스프라이트라 아트 1픽셀 = 캔버스 6단위.
    /// 아이콘은 Painter/Sdf로 크게 그린 뒤 블록 평균으로 줄이고 1픽셀 외곽선을 두른다.
    /// </summary>
    public static class HudArt
    {
        /// <summary>HUD 아이콘 한 변 (텍셀, 외곽선 포함). 10텍셀 = 60단위.</summary>
        public const int IconPx = 10;
        /// <summary>아이콘 화면 크기 (캔버스 단위, ×1).</summary>
        public const float IconUnits = IconPx * SceneRig.PixelScale;

        const float OutlineWidth = 0.07f;
        static readonly Color Outline = new Color(0.04f, 0.03f, 0.04f, 1f);
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        // ───────────── 아이콘 ─────────────

        /// <summary>공격 의도: 칼.</summary>
        public static Sprite Sword => Icon("sword", p =>
        {
            Func<Vector2, float> blade = q => Mathf.Min(
                Sdf.Segment(q, new Vector2(-0.3f, -0.3f), new Vector2(0.5f, 0.5f), 0.14f),
                Sdf.Triangle(q, new Vector2(0.38f, 0.62f), new Vector2(0.62f, 0.38f), new Vector2(0.82f, 0.82f)));
            Func<Vector2, float> guard = q => Sdf.Segment(q, new Vector2(-0.6f, -0.1f), new Vector2(-0.1f, -0.6f), 0.11f);
            Func<Vector2, float> handle = q => Mathf.Min(
                Sdf.Segment(q, new Vector2(-0.38f, -0.38f), new Vector2(-0.66f, -0.66f), 0.1f),
                Sdf.Circle(q, new Vector2(-0.74f, -0.74f), 0.13f));
            p.Fill(blade, new Color(0.9f, 0.9f, 0.94f));
            p.Fill(q => Mathf.Max(blade(q), (q.x - q.y) * 0.7f), new Color(0.6f, 0.6f, 0.7f));
            p.Fill(guard, new Color(0.85f, 0.65f, 0.28f));
            p.Fill(handle, new Color(0.5f, 0.12f, 0.12f));
        });

        /// <summary>방어 의도/배지: 방패.</summary>
        public static Sprite Shield => Icon("shield", p =>
        {
            Func<Vector2, float> shape = q => Mathf.Min(
                Sdf.Box(q, new Vector2(0f, 0.28f), new Vector2(0.72f, 0.56f), 0.1f),
                Sdf.Triangle(q, new Vector2(-0.72f, 0.1f), new Vector2(0.72f, 0.1f), new Vector2(0f, -0.92f)));
            p.Fill(shape, new Color(0.62f, 0.75f, 0.92f));
            p.Fill(q => shape(q) + 0.18f, new Color(0.3f, 0.45f, 0.68f));
            p.Fill(q => Mathf.Max(shape(q) + 0.18f, q.x), new Color(0.4f, 0.56f, 0.8f));
        });

        /// <summary>판돈 올리기: 칩 더미 + 위 화살표.</summary>
        public static Sprite StakeUp => Icon("stake", p =>
        {
            for (int i = 0; i < 3; i++)
            {
                float y = -0.62f + i * 0.3f;
                Func<Vector2, float> chip = q => Sdf.Box(q, new Vector2(-0.22f, y), new Vector2(0.55f, 0.14f), 0.05f);
                p.Fill(chip, i % 2 == 0 ? new Color(0.8f, 0.14f, 0.16f) : new Color(0.92f, 0.88f, 0.8f));
            }
            Func<Vector2, float> arrow = q => Mathf.Min(
                Sdf.Triangle(q, new Vector2(0.22f, 0.3f), new Vector2(0.94f, 0.3f), new Vector2(0.58f, 0.92f)),
                Sdf.Box(q, new Vector2(0.58f, -0.05f), new Vector2(0.16f, 0.38f), 0f));
            p.Fill(arrow, new Color(1f, 0.8f, 0.32f));
        });

        /// <summary>소각: 불꽃.</summary>
        public static Sprite Flame => Icon("flame", p =>
        {
            Func<Vector2, float> outer = q => Mathf.Min(
                Sdf.Circle(q, new Vector2(0f, -0.32f), 0.58f),
                Sdf.Triangle(q, new Vector2(-0.5f, -0.2f), new Vector2(0.5f, -0.2f), new Vector2(0.08f, 0.95f)));
            Func<Vector2, float> mid = q => Mathf.Min(
                Sdf.Circle(q, new Vector2(0f, -0.42f), 0.38f),
                Sdf.Triangle(q, new Vector2(-0.32f, -0.36f), new Vector2(0.32f, -0.36f), new Vector2(-0.04f, 0.5f)));
            p.Fill(outer, new Color(0.92f, 0.28f, 0.08f));
            p.Fill(mid, new Color(1f, 0.62f, 0.15f));
            p.Fill(q => Sdf.Circle(q, new Vector2(0f, -0.5f), 0.2f), new Color(1f, 0.92f, 0.55f));
        });

        /// <summary>HP: 하트.</summary>
        public static Sprite Heart => Icon("heart", p =>
        {
            Func<Vector2, float> shape = q => Mathf.Min(
                Mathf.Min(Sdf.Circle(q, new Vector2(-0.4f, 0.28f), 0.46f), Sdf.Circle(q, new Vector2(0.4f, 0.28f), 0.46f)),
                Sdf.Triangle(q, new Vector2(-0.84f, 0.18f), new Vector2(0.84f, 0.18f), new Vector2(0f, -0.86f)));
            p.Fill(shape, new Color(0.85f, 0.12f, 0.15f));
            p.Fill(q => Sdf.Circle(q, new Vector2(-0.42f, 0.38f), 0.16f), new Color(1f, 0.7f, 0.7f));
        });

        /// <summary>리롤 토큰: 동전 + 회전 화살표.</summary>
        public static Sprite Token => Icon("token", p =>
        {
            p.Fill(q => Sdf.Circle(q, Vector2.zero, 0.95f), new Color(0.3f, 0.62f, 0.66f));
            p.Fill(q => Sdf.Circle(q, Vector2.zero, 0.72f), new Color(0.18f, 0.4f, 0.46f));
            Func<Vector2, float> ring = q => Mathf.Max(Mathf.Abs(Sdf.Circle(q, Vector2.zero, 0.42f)) - 0.13f,
                -Sdf.Box(q, new Vector2(0.4f, 0.4f), new Vector2(0.24f, 0.24f), 0f));
            p.Fill(ring, new Color(0.9f, 0.97f, 0.95f));
        });

        /// <summary>칩(재화): 금빛 카지노 칩.</summary>
        public static Sprite Chip => Icon("chip", p =>
        {
            p.Fill(q => Sdf.Circle(q, Vector2.zero, 0.95f), new Color(0.95f, 0.72f, 0.2f));
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI * 0.5f;
                var c = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.78f;
                p.Fill(q => Sdf.Circle(q, c, 0.18f), new Color(0.6f, 0.1f, 0.1f));
            }
            p.Fill(q => Sdf.Circle(q, Vector2.zero, 0.5f), new Color(0.75f, 0.5f, 0.1f));
            p.Fill(q => Sdf.Circle(q, Vector2.zero, 0.3f), new Color(1f, 0.88f, 0.45f));
        });

        /// <summary>무력화: 금지 표시(원 + 사선).</summary>
        public static Sprite Ban => Icon("ban", p =>
        {
            Func<Vector2, float> ring = q => Mathf.Abs(Sdf.Circle(q, Vector2.zero, 0.7f)) - 0.17f;
            Func<Vector2, float> bar = q => Sdf.Segment(q, new Vector2(-0.5f, 0.5f), new Vector2(0.5f, -0.5f), 0.16f);
            p.Fill(q => Mathf.Min(ring(q), bar(q)), new Color(0.38f, 0.88f, 0.95f));
        });

        // ───────────── 직접 찍은 픽셀 ─────────────

        /// <summary>AP 구슬 9×9 (회색조 — Image.color로 틴트).</summary>
        public static Sprite Orb => Cached("orb", () =>
        {
            var c = new PixelCanvas(9, 9);
            c.Disc(4.5f, 4.5f, 4.5f, new Color(0.1f, 0.1f, 0.1f));
            c.Disc(4.5f, 4.5f, 3.6f, new Color(0.62f, 0.62f, 0.62f));
            c.Disc(4f, 5f, 2.4f, new Color(0.82f, 0.82f, 0.82f));
            c.Set(3, 6, Color.white);
            c.Set(3, 5, Color.white);
            c.Set(2, 5, Color.white);
            return c.ToSprite("Hud_Orb");
        });

        /// <summary>층 진행 마름모 5×7 (흰색, 틴트).</summary>
        public static Sprite Diamond => Cached("diamond", () =>
        {
            var c = new PixelCanvas(5, 7);
            for (int y = 0; y < 7; y++)
            {
                int half = 3 - Mathf.Abs(y - 3);
                int hw = Mathf.Min(2, half);
                c.HLine(2 - hw, 2 + hw, y, Color.white);
            }
            return c.ToSprite("Hud_Diamond");
        });

        /// <summary>
        /// 픽셀 패널 9-slice (7×7, 테두리 3텍셀): 검은 외곽선(모서리 깎음) + border 1픽셀 + 안쪽 그림자 + body.
        /// border.a == 0이면 외곽선 + body만.
        /// </summary>
        public static Sprite Panel(Color body, Color border)
        {
            string key = "panel_" + ColorUtility.ToHtmlStringRGBA(body) + ColorUtility.ToHtmlStringRGBA(border);
            return Cached(key, () =>
            {
                var c = new PixelCanvas(7, 7);
                var dark = new Color(0f, 0f, 0f, Mathf.Max(body.a, border.a));
                c.Rect(1, 0, 5, 7, dark);
                c.Rect(0, 1, 7, 5, dark);
                if (border.a > 0f)
                {
                    c.Rect(1, 1, 5, 5, border);
                    var shade = Color.Lerp(body, Color.black, 0.45f);
                    shade.a = body.a;
                    c.Rect(2, 2, 3, 3, shade);
                    c.Rect(2, 2, 3, 2, body);
                }
                else c.Rect(1, 1, 5, 5, body);
                return c.ToSprite("Hud_Panel", new Vector4(3, 3, 3, 3));
            });
        }

        /// <summary>작은 알약 9-slice (3×3, 테두리 1텍셀 = 6단위, 모서리 깎음). 높이 24~36의 상태 칩·게이지 칸용.</summary>
        public static Sprite Pill(Color body, Color border)
        {
            string key = "pill_" + ColorUtility.ToHtmlStringRGBA(body) + ColorUtility.ToHtmlStringRGBA(border);
            return Cached(key, () =>
            {
                var c = new PixelCanvas(3, 3);
                c.Set(1, 0, border); c.Set(1, 2, border); c.Set(0, 1, border); c.Set(2, 1, border);
                c.Set(1, 1, body);
                return c.ToSprite("Hud_Pill", new Vector4(1, 1, 1, 1));
            });
        }

        /// <summary>바 채움 칸 (8×4, 흰색 틴트, Tiled로 반복): 위 하이라이트 + 오른쪽 1픽셀 칸막이.</summary>
        public static Sprite BarSegment => Cached("barseg", () =>
        {
            var c = new PixelCanvas(8, 4);
            c.Rect(0, 0, 7, 4, new Color(0.78f, 0.78f, 0.78f));
            c.HLine(0, 6, 3, Color.white);
            c.HLine(0, 6, 0, new Color(0.55f, 0.55f, 0.55f));
            c.VLine(7, 0, 3, new Color(0f, 0f, 0f, 0.55f));
            return c.ToSprite("Hud_BarSeg");
        });

        /// <summary>가장자리가 불투명한 비네트 (흰색 — 틴트). 80×45 텍셀, 알파 4단계 + 디더.</summary>
        public static Sprite Vignette => Cached("vignette", () =>
        {
            const int w = 80, h = 45;
            var c = new PixelCanvas(w, h);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f) / w * 2f - 1f, dy = (y + 0.5f) / h * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.2f;
                float a = Mathf.Clamp01((d - 0.42f) / 0.6f);
                float level = Mathf.Floor(a * 4f + PixelCanvas.Bayer(x, y)) / 4f;
                if (level > 0f) c.Set(x, y, new Color(1f, 1f, 1f, Mathf.Min(1f, level)));
            }
            return c.ToSprite("Hud_Vignette");
        });

        // ───────────── 내부 ─────────────

        /// <summary>
        /// Painter로 그린 그림을 (px-2)×(px-2)로 블록 평균해 줄이고 1픽셀 외곽선을 두른 px×px 픽셀 스프라이트.
        /// HandArt 등 다른 모듈도 쓴다.
        /// </summary>
        public static Sprite Pixelate(string name, int px, Action<Painter> draw)
        {
            int inner = px - 2, block = 8, size = inner * block;
            var p = new Painter(size);
            draw(p);
            var src = p.Pixels;
            var c = new PixelCanvas(px, px);
            for (int by = 0; by < inner; by++)
            for (int bx = 0; bx < inner; bx++)
            {
                Color sum = Color.clear;
                float alpha = 0f;
                for (int y = 0; y < block; y++)
                for (int x = 0; x < block; x++)
                {
                    var q = src[(by * block + y) * size + bx * block + x];
                    sum += q * q.a;
                    alpha += q.a;
                }
                float cover = alpha / (block * block);
                if (cover < 0.45f) continue;
                var rgb = sum / alpha;
                c.Set(bx + 1, by + 1, new Color(rgb.r, rgb.g, rgb.b, 1f));
            }
            c.Outline(Outline);
            return c.ToSprite(name);
        }

        static Sprite Icon(string key, Action<Painter> draw) => Cached(key, () => Pixelate("Hud_" + key, IconPx, draw));

        static Sprite Cached(string key, Func<Sprite> make)
        {
            if (cache.TryGetValue(key, out var s) && s != null) return s;
            s = make();
            cache[key] = s;
            return s;
        }
    }
}
