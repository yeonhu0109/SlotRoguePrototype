using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.View
{
    /// <summary>
    /// 슬롯 머신 전용 픽셀 그림 + 배치 헬퍼. 좌표는 전부 아트 픽셀(1 = 캔버스 6단위), 부모 왼쪽 아래 기준.
    /// 버건디 몸체 + 놋쇠 장식, 어두운 지하 카지노 톤.
    /// </summary>
    static class SlotArt
    {
        const int P = SceneRig.PixelScale;

        // ── 팔레트 ──
        public static readonly Color Outline = new Color(0.05f, 0.03f, 0.04f);
        public static readonly Color Body = new Color(0.42f, 0.06f, 0.09f);
        public static readonly Color BodyHi = new Color(0.6f, 0.13f, 0.15f);
        public static readonly Color BodyDark = new Color(0.22f, 0.03f, 0.05f);
        public static readonly Color BodyDeep = new Color(0.13f, 0.02f, 0.035f);
        public static readonly Color Brass = new Color(0.85f, 0.65f, 0.28f);
        public static readonly Color BrassHi = new Color(1f, 0.87f, 0.52f);
        public static readonly Color BrassDark = new Color(0.5f, 0.33f, 0.12f);
        public static readonly Color Interior = new Color(0.03f, 0.02f, 0.025f);
        public static readonly Color ReelBand = new Color(0.9f, 0.85f, 0.76f);
        public static readonly Color SignText = new Color(1f, 0.78f, 0.3f);

        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        static Sprite Cached(string key, Func<Sprite> make)
        {
            if (cache.TryGetValue(key, out var s) && s != null) return s;
            s = make();
            cache[key] = s;
            return s;
        }

        // ───────────── 배치 ─────────────

        /// <summary>부모 왼쪽 아래 기준 (x, y) 아트 픽셀에 스프라이트를 원래 크기로.</summary>
        public static Image Px(Transform parent, string name, Sprite sprite, int x, int y, Color? color = null)
        {
            var img = UIFactory.PixelImage(parent, name, sprite, 1, color);
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = new Vector2(x * P, y * P);
            return img;
        }

        /// <summary>(x, y, w, h) 아트 픽셀 단색 사각형.</summary>
        public static Image Block(Transform parent, string name, int x, int y, int w, int h, Color color)
        {
            var img = Px(parent, name, Pixel, x, y, color);
            SetRect(img.rectTransform, x, y, w, h);
            return img;
        }

        public static void SetRect(RectTransform rt, int x, int y, int w, int h)
        {
            rt.anchoredPosition = new Vector2(x * P, y * P);
            rt.sizeDelta = new Vector2(w * P, h * P);
        }

        /// <summary>부모를 꽉 채우는 빈 컨테이너 (그리기 순서용 레이어).</summary>
        public static RectTransform Layer(Transform parent, string name) => UIFactory.Stretch(UIFactory.Rect(parent, name));

        // ───────────── 스프라이트 ─────────────

        public static Sprite Pixel => Cached("px", () =>
        {
            var c = new PixelCanvas(1, 1);
            c.Set(0, 0, Color.white);
            return c.ToSprite("SlotPixel");
        });

        /// <summary>3×3 전구 (모서리 없는 + 모양 + 가운데 반사점은 틴트 후 밝게 보이도록 흰색).</summary>
        public static Sprite Bulb => Cached("bulb", () =>
        {
            var c = new PixelCanvas(3, 3);
            var body = new Color(0.82f, 0.82f, 0.82f);
            c.Rect(1, 0, 1, 3, body);
            c.Rect(0, 1, 3, 1, body);
            c.Set(1, 1, Color.white);
            return c.ToSprite("SlotBulb");
        });

        /// <summary>9×9 전구 헤일로. 알파 단계 + 디더.</summary>
        public static Sprite Halo => Cached("halo", () =>
        {
            const int n = 9;
            var c = new PixelCanvas(n, n);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                float level = Mathf.Floor(a * 3f + PixelCanvas.Bayer(x, y)) / 3f;
                if (level > 0f) c.Set(x, y, new Color(1f, 1f, 1f, Mathf.Min(level, 1f) * 0.8f));
            }
            return c.ToSprite("SlotHalo");
        });

        /// <summary>칸 하이라이트 테두리 (9-slice, 바깥 1px 진하게 + 안쪽 1px 반투명).</summary>
        public static Sprite CellFrame => Cached("cellFrame", () =>
        {
            var c = new PixelCanvas(6, 6);
            c.Frame(1, 1, 4, 4, new Color(1f, 1f, 1f, 0.45f));
            c.Frame(0, 0, 6, 6, Color.white);
            c.Set(0, 0, Color.clear); c.Set(5, 0, Color.clear); c.Set(0, 5, Color.clear); c.Set(5, 5, Color.clear);
            return c.ToSprite("SlotCellFrame", new Vector4(2, 2, 2, 2));
        });

        /// <summary>레버 손잡이 공 (7×7, 흰색 → 틴트).</summary>
        public static Sprite Knob => Cached("knob", () =>
        {
            var c = new PixelCanvas(7, 7);
            c.Disc(3.5f, 3.5f, 3.5f, new Color(0.62f, 0.62f, 0.62f));
            c.Disc(3.2f, 3.8f, 2.6f, new Color(0.85f, 0.85f, 0.85f));
            c.Set(2, 4, Color.white); c.Set(2, 5, Color.white); c.Set(3, 5, Color.white);
            c.Outline(Outline);
            return c.ToSprite("SlotKnob");
        });

        /// <summary>레버 축 허브 (5×5 놋쇠).</summary>
        public static Sprite Hub => Cached("hub", () =>
        {
            var c = new PixelCanvas(5, 5);
            c.Disc(2.5f, 2.5f, 2.5f, BrassDark);
            c.Disc(2.5f, 2.5f, 1.6f, Brass);
            c.Set(2, 3, BrassHi);
            return c.ToSprite("SlotHub");
        });

        /// <summary>릴 창 위 유리 그늘: 위·아래 가장자리를 디더로 어둡게 (원통 느낌).</summary>
        public static Sprite WindowShade => Cached("shade", () =>
        {
            const int w = SlotCabinet.WindowW, h = SlotCabinet.WindowH;
            var c = new PixelCanvas(w, h);
            var dark = new Color(0f, 0f, 0f, 0.55f);
            c.DitherGradientV(0, h - 8, w, 8, dark, 0f, 0.9f);
            c.DitherGradientV(0, 0, w, 8, dark, 0.9f, 0f);
            c.HLine(0, w - 1, h - 1, new Color(0f, 0f, 0f, 0.8f));
            // 유리 반사 사선
            var glint = new Color(1f, 1f, 1f, 0.08f);
            for (int i = 0; i < 10; i++) { c.Set(4 + i, h - 4 - i, glint); c.Set(5 + i, h - 4 - i, glint); }
            return c.ToSprite("SlotWindowShade");
        });

        // ───────────── 캐비닛 본체 ─────────────

        /// <summary>정적인 캐비닛 그림 전체 (몸체·창 틀·표지판·배출구·레버 받침). 크기 = SlotCabinet.Width × Height.</summary>
        public static Sprite Cabinet => Cached("cabinet", () =>
        {
            var c = new PixelCanvas(SlotCabinet.Width, SlotCabinet.Height);
            const int bodyW = SlotCabinet.BodyW;

            // 받침대
            c.Rect(1, 0, bodyW - 2, 3, BodyDeep);
            c.HLine(1, bodyW - 2, 2, BodyDark);

            // 몸체: 왼쪽 밝게, 오른쪽 어둡게, 아래로 갈수록 디더 그늘
            c.Rect(0, 3, bodyW, 81, Body);
            c.Rect(1, 3, 2, 81, BodyHi);
            c.Rect(bodyW - 3, 3, 2, 81, BodyDark);
            c.DitherGradientV(0, 3, bodyW, 18, BodyDeep, 0.55f, 0f);
            c.VLine(0, 3, 83, BrassDark);
            c.VLine(bodyW - 1, 3, 83, BrassDark);

            // 콘솔 패널 + 놋쇠 띠
            c.Rect(4, 4, bodyW - 8, 14, BodyDark);
            c.Frame(3, 3, bodyW - 6, 16, BrassDark);
            c.HLine(0, bodyW - 1, 19, Brass);
            c.HLine(0, bodyW - 1, 20, BrassHi);

            // 카드 배출구: 놋쇠 판 + 검은 슬롯 + 아랫입술
            c.Rect(24, 6, 32, 10, BrassDark);
            c.Rect(25, 7, 30, 8, Brass);
            c.HLine(25, 54, 14, BrassHi);
            c.Rect(27, 9, 26, 3, Interior);
            c.HLine(27, 52, 12, BrassDark);
            c.HLine(26, 53, 8, BrassHi);
            c.HLine(24, 55, 6, Outline);
            // 콘솔 리벳
            foreach (int x in new[] { 7, 17, 62, 72 }) { c.Set(x, 11, BrassHi); c.Set(x, 10, BrassDark); }

            // 릴 창: 놋쇠 테 → 검은 테 → 안쪽
            int wx = SlotCabinet.WindowX, wy = SlotCabinet.WindowY, ww = SlotCabinet.WindowW, wh = SlotCabinet.WindowH;
            c.Rect(wx - 2, wy - 2, ww + 4, wh + 4, Brass);
            c.HLine(wx - 2, wx + ww + 1, wy + wh + 1, BrassHi);
            c.VLine(wx - 2, wy - 2, wy + wh + 1, BrassHi);
            c.HLine(wx - 2, wx + ww + 1, wy - 2, BrassDark);
            c.VLine(wx + ww + 1, wy - 2, wy + wh + 1, BrassDark);
            c.Rect(wx - 1, wy - 1, ww + 2, wh + 2, Outline);
            c.Rect(wx, wy, ww, wh, Interior);
            // 릴 사이 칸막이 (놋쇠 선)
            for (int i = 1; i < 3; i++)
            {
                int dx = wx + i * SlotCabinet.ReelPitch - 2;
                c.VLine(dx, wy, wy + wh - 1, BrassDark);
                c.VLine(dx + 1, wy, wy + wh - 1, Outline);
            }

            // 행 램프 소켓
            for (int row = 0; row < 3; row++)
            {
                int y = SlotCabinet.RowLampY(row);
                foreach (int x in new[] { SlotCabinet.RowLampLeftX, SlotCabinet.RowLampRightX })
                {
                    c.Rect(x - 1, y - 1, 5, 5, BrassDark);
                    c.Rect(x, y, 3, 3, Outline);
                }
            }

            // 표지판
            c.Rect(1, 84, bodyW - 2, 12, Outline);
            c.Rect(2, 85, bodyW - 4, 10, BodyDeep);
            c.Frame(1, 84, bodyW - 2, 12, Brass);
            c.HLine(2, bodyW - 3, 95, BrassHi);
            DrawText(c, "JACKPOT", 27, 86, SignText, BrassDark);
            // 체이스 전구·게이지 소켓
            for (int i = 0; i < SlotCabinet.ChaseCount; i++) c.Rect(SlotCabinet.ChaseX(i), SlotCabinet.ChaseY, 3, 3, Outline);
            foreach (int x in SlotCabinet.GaugeX)
            {
                c.Rect(x - 1, SlotCabinet.GaugeY - 1, 5, 5, BrassDark);
                c.Rect(x, SlotCabinet.GaugeY, 3, 3, Outline);
            }

            // 레버 받침 (몸체 오른쪽)
            int px = SlotCabinet.LeverPivotX, py = SlotCabinet.LeverPivotY;
            c.Rect(bodyW, py - 7, 3, 15, Outline);
            c.Rect(bodyW, py - 6, 2, 13, BodyDark);
            c.VLine(bodyW, py - 6, py + 6, BrassDark);
            c.Rect(bodyW + 2, py - 1, px - bodyW - 2, 3, BrassDark);
            return c.ToSprite("SlotCabinet");
        });

        // ── 3×5 픽셀 글자 (표지판용) ──
        static readonly Dictionary<char, string[]> Glyphs = new Dictionary<char, string[]>
        {
            ['J'] = new[] { "001", "001", "001", "101", "010" },
            ['A'] = new[] { "010", "101", "111", "101", "101" },
            ['C'] = new[] { "011", "100", "100", "100", "011" },
            ['K'] = new[] { "101", "101", "110", "101", "101" },
            ['P'] = new[] { "110", "101", "110", "100", "100" },
            ['O'] = new[] { "010", "101", "101", "101", "010" },
            ['T'] = new[] { "111", "010", "010", "010", "010" },
        };

        /// <summary>(x, y) = 첫 글자 왼쪽 아래. 그림자는 1px 아래.</summary>
        static void DrawText(PixelCanvas c, string text, int x, int y, Color color, Color shadow)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                int cx = x;
                foreach (char ch in text)
                {
                    if (Glyphs.TryGetValue(ch, out var rows))
                        for (int r = 0; r < 5; r++)
                        for (int i = 0; i < 3; i++)
                            if (rows[r][i] == '1')
                                c.Set(cx + i, y + 4 - r - (pass == 0 ? 1 : 0), pass == 0 ? shadow : color);
                    cx += 4;
                }
            }
        }
    }
}
