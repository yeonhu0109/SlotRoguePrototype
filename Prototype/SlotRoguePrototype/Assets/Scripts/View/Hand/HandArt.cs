using System;
using System.Collections.Generic;
using UnityEngine;

namespace SlotRogue.View
{
    /// <summary>
    /// 손패 전용 픽셀 스프라이트 (전부 캐시, PPU <see cref="SceneRig.PixelPPU"/> → 아트 1픽셀 = 캔버스 6단위).
    /// 카드 앞면은 심볼 색/강화 여부별로 통째로 굽고, 나머지는 흰색으로 그려 Image.color로 틴트한다.
    /// </summary>
    public static class HandArt
    {
        /// <summary>카드 크기 (텍셀). 28×44 = 168×264 단위.</summary>
        public const int CardW = 28, CardH = 44;

        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        static readonly Color Ink = new Color(0.03f, 0.02f, 0.03f, 1f);

        // 카드 앞면 안의 영역 (텍셀, 왼쪽 아래 원점). HandCard가 글자/아이콘 위치를 여기서 계산한다.
        /// <summary>그림 창 (테두리 포함): x 3~24, y 20~41.</summary>
        public static readonly RectInt ArtWindow = new RectInt(3, 20, 22, 22);
        /// <summary>이름 줄: y 14~19.</summary>
        public static readonly RectInt NameBand = new RectInt(3, 14, 22, 6);
        /// <summary>설명 영역: y 3~12.</summary>
        public static readonly RectInt DescBand = new RectInt(3, 3, 22, 10);

        /// <summary>
        /// 카드 앞면: 검은 외곽선(모서리 깎음) → 심볼 색 테두리 → 어두운 안쪽 테두리 → 어두운 몸통,
        /// 위에는 그림 창(아래쪽에 심볼 색 디더 조명), 이름 아래 디더 구분선. 강화 카드는 금테 + 모서리 징.
        /// </summary>
        public static Sprite CardFace(Color symbol, bool upgraded) =>
            Cached("face_" + ColorUtility.ToHtmlStringRGB(symbol) + (upgraded ? "_up" : ""), () =>
            {
                var c = new PixelCanvas(CardW, CardH);
                var border = upgraded ? Theme.Gold : symbol;
                var borderDark = Color.Lerp(border, Color.black, 0.55f);
                var body = Color.Lerp(symbol, new Color(0.035f, 0.03f, 0.04f), upgraded ? 0.84f : 0.88f);
                body.a = 1f;
                var window = new Color(0.015f, 0.012f, 0.02f, 1f);

                Silhouette(c, Ink);
                c.Rect(1, 1, CardW - 2, CardH - 2, border);
                c.Set(1, 1, Ink); c.Set(CardW - 2, 1, Ink); c.Set(1, CardH - 2, Ink); c.Set(CardW - 2, CardH - 2, Ink);
                c.Rect(2, 2, CardW - 4, CardH - 4, borderDark);
                c.Rect(3, 3, CardW - 6, CardH - 6, body);
                // 몸통 아래쪽을 살짝 어둡게 (디더)
                c.DitherGradientV(3, 3, CardW - 6, 12, Color.black, 0.45f, 0f);

                // 그림 창
                var w = ArtWindow;
                c.Frame(w.x, w.y, w.width, w.height, borderDark);
                c.Rect(w.x + 1, w.y + 1, w.width - 2, w.height - 2, window);
                // 창 아래쪽에만 은은한 심볼 색 조명 (밝기 낮게, 아래 8줄)
                var glow = Color.Lerp(window, symbol, upgraded ? 0.3f : 0.22f);
                glow.a = 1f;
                c.DitherGradientV(w.x + 1, w.y + 1, w.width - 2, 8, glow, 0.6f, 0f);

                // 이름 아래 구분선 (가운데가 진한 디더)
                for (int x = 5; x < CardW - 5; x++)
                {
                    float t = 1f - Mathf.Abs((x - (CardW - 1) * 0.5f) / ((CardW - 10) * 0.5f));
                    if (t * 1.2f > PixelCanvas.Bayer(x, NameBand.y - 1)) c.Set(x, NameBand.y - 1, border);
                }

                if (upgraded)
                {
                    var stud = new Color(1f, 0.95f, 0.7f);
                    c.Set(2, 2, stud); c.Set(CardW - 3, 2, stud); c.Set(2, CardH - 3, stud); c.Set(CardW - 3, CardH - 3, stud);
                }
                return c.ToSprite("HandCardFace");
            });

        /// <summary>카드 모양 흰색 실루엣 (그림자/어둡게/섬광 덮개).</summary>
        public static Sprite CardShape => Cached("shape", () =>
        {
            var c = new PixelCanvas(CardW, CardH);
            Silhouette(c, Color.white);
            return c.ToSprite("HandCardShape");
        });

        /// <summary>비용 배지 속 (9×9 팔각, 흰색 틴트).</summary>
        public static Sprite BadgeFill => Cached("badgeFill", () =>
        {
            var c = new PixelCanvas(9, 9);
            Octagon(c, 0, 9, 2, Color.white);
            // 위쪽 하이라이트 / 아래쪽 그림자 (틴트 후에도 입체감)
            c.HLine(2, 6, 8, new Color(1f, 1f, 1f, 1f));
            c.HLine(2, 6, 0, new Color(0.6f, 0.6f, 0.6f, 1f));
            return c.ToSprite("HandBadgeFill");
        });

        /// <summary>비용 배지 테두리 (11×11 팔각 고리, 바깥 검은 외곽선 + 흰색 틴트 고리).</summary>
        public static Sprite BadgeRing => Cached("badgeRing", () =>
        {
            var c = new PixelCanvas(11, 11);
            Octagon(c, 0, 11, 3, Ink);
            Octagon(c, 1, 9, 2, Color.white);
            // 속은 비워 BadgeFill이 보이게
            var hole = new PixelCanvas(11, 11);
            Octagon(hole, 2, 7, 2, Color.white);
            var px = new Color[11 * 11];
            for (int y = 0; y < 11; y++)
            for (int x = 0; x < 11; x++)
                px[y * 11 + x] = hole.Get(x, y).a > 0f ? Color.clear : c.Get(x, y);
            var o = new PixelCanvas(11, 11);
            o.Blit(px, 11, 11, 0, 0);
            return o.ToSprite("HandBadgeRing");
        });

        /// <summary>네 갈래 픽셀 별 (7×7, 반짝임).</summary>
        public static Sprite Star => Cached("star", () =>
        {
            var c = new PixelCanvas(7, 7);
            c.VLine(3, 0, 6, new Color(1f, 1f, 1f, 0.75f));
            c.HLine(0, 6, 3, new Color(1f, 1f, 1f, 0.75f));
            c.VLine(3, 1, 5, Color.white);
            c.HLine(1, 5, 3, Color.white);
            c.Set(2, 2, new Color(1f, 1f, 1f, 0.5f)); c.Set(4, 4, new Color(1f, 1f, 1f, 0.5f));
            c.Set(2, 4, new Color(1f, 1f, 1f, 0.5f)); c.Set(4, 2, new Color(1f, 1f, 1f, 0.5f));
            return c.ToSprite("HandStar");
        });

        /// <summary>가운데만 밝은 세로 띠 (빛 훑기). 알파를 계단으로 끊은 8×1 픽셀.</summary>
        public static Sprite Stripe => Cached("stripe", () =>
        {
            var c = new PixelCanvas(8, 1);
            float[] a = { 0.25f, 0.5f, 0.75f, 1f, 1f, 0.75f, 0.5f, 0.25f };
            for (int x = 0; x < 8; x++) c.Set(x, 0, new Color(1f, 1f, 1f, a[x]));
            return c.ToSprite("HandStripe");
        });

        // ───────────── 내부 ─────────────

        /// <summary>모서리 1픽셀 깎은 카드 실루엣.</summary>
        static void Silhouette(PixelCanvas c, Color color)
        {
            c.Rect(1, 0, c.Width - 2, c.Height, color);
            c.Rect(0, 1, c.Width, c.Height - 2, color);
        }

        /// <summary>(o, o)에서 한 변 n, 모서리를 cut만큼 깎은 팔각형.</summary>
        static void Octagon(PixelCanvas c, int o, int n, int cut, Color color)
        {
            for (int y = 0; y < n; y++)
            {
                int d = Mathf.Max(0, cut - Mathf.Min(y, n - 1 - y));
                c.HLine(o + d, o + n - 1 - d, o + y, color);
            }
        }

        static Sprite Cached(string key, Func<Sprite> make)
        {
            if (cache.TryGetValue(key, out var s) && s != null) return s;
            s = make();
            cache[key] = s;
            return s;
        }
    }
}
