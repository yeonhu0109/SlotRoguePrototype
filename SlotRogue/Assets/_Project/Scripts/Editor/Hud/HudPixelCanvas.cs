using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SlotRogue.EditorTools
{
    /// <summary>
    /// 에디터 전용 저해상도 픽셀 그림판 (프로토타입 PixelCanvas). 좌표는 텍셀, (0,0) = 왼쪽 아래.
    /// 손패·HUD 아트를 PNG로 한 번 구울 때 쓴다 (<see cref="Save"/>). 결과 PNG가 원본 에셋이다.
    /// </summary>
    public sealed class HudPixelCanvas
    {
        public readonly int Width, Height;
        readonly Color[] px;

        public HudPixelCanvas(int width, int height)
        {
            Width = width;
            Height = height;
            px = new Color[width * height];
        }

        public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

        public Color Get(int x, int y) => InBounds(x, y) ? px[y * Width + x] : Color.clear;

        /// <summary>한 점. 알파가 1 미만이면 아래 색과 섞는다.</summary>
        public void Set(int x, int y, Color c)
        {
            if (!InBounds(x, y) || c.a <= 0f) return;
            ref Color dst = ref px[y * Width + x];
            if (c.a >= 1f || dst.a <= 0f) { dst = c; return; }
            float outA = c.a + dst.a * (1f - c.a);
            Color rgb = (c * c.a + dst * dst.a * (1f - c.a)) / outA;
            dst = new Color(rgb.r, rgb.g, rgb.b, outA);
        }

        public void Rect(int x, int y, int w, int h, Color c)
        {
            for (int j = y; j < y + h; j++)
            for (int i = x; i < x + w; i++)
                Set(i, j, c);
        }

        /// <summary>1픽셀 두께 사각 테두리.</summary>
        public void Frame(int x, int y, int w, int h, Color c)
        {
            HLine(x, x + w - 1, y, c);
            HLine(x, x + w - 1, y + h - 1, c);
            VLine(x, y, y + h - 1, c);
            VLine(x + w - 1, y, y + h - 1, c);
        }

        public void HLine(int x0, int x1, int y, Color c) { for (int x = x0; x <= x1; x++) Set(x, y, c); }
        public void VLine(int x, int y0, int y1, Color c) { for (int y = y0; y <= y1; y++) Set(x, y, c); }

        /// <summary>세로 그라데이션을 디더로: 아래(bottom)에서 위(top)로 density가 바뀐다.</summary>
        public void DitherGradientV(int x, int y, int w, int h, Color c, float bottom, float top)
        {
            for (int j = y; j < y + h; j++)
            {
                float t = h <= 1 ? 0f : (j - y) / (float)(h - 1);
                float d = Mathf.Lerp(bottom, top, t);
                for (int i = x; i < x + w; i++)
                    if (d > Bayer(i, j)) Set(i, j, c);
            }
        }

        /// <summary>채운 원 (픽셀 중심 기준).</summary>
        public void Disc(float cx, float cy, float r, Color c)
        {
            int x0 = Mathf.FloorToInt(cx - r), x1 = Mathf.CeilToInt(cx + r);
            int y0 = Mathf.FloorToInt(cy - r), y1 = Mathf.CeilToInt(cy + r);
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                if (dx * dx + dy * dy <= r * r) Set(x, y, c);
            }
        }

        /// <summary>불투명 픽셀 둘레(상하좌우 이웃)에 1픽셀 외곽선을 두른다.</summary>
        public void Outline(Color c)
        {
            var mark = new bool[px.Length];
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                if (px[y * Width + x].a > 0f) continue;
                if (Get(x - 1, y).a > 0f || Get(x + 1, y).a > 0f || Get(x, y - 1).a > 0f || Get(x, y + 1).a > 0f)
                    mark[y * Width + x] = true;
            }
            for (int i = 0; i < px.Length; i++) if (mark[i]) px[i] = c;
        }

        static readonly int[] BayerMatrix = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

        /// <summary>4×4 Bayer 임계값 [0,1).</summary>
        public static float Bayer(int x, int y) => (BayerMatrix[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;

        // ───────────── 저장 ─────────────

        /// <summary>
        /// PNG로 저장하고 임포트한다 (PixelArtImporter → Point·PPU 100/6 스프라이트).
        /// border(텍셀, 왼·아래·오른·위)가 있으면 9-slice 테두리를 지정한다.
        /// </summary>
        public void Save(string assetPath, Vector4 border = default)
        {
            HudUiBuilder.EnsureFolder(Path.GetDirectoryName(assetPath));
            var tex = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            var ti = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            if (ti != null && (ti.spriteBorder != border || ti.textureType != TextureImporterType.Sprite))
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.spriteBorder = border;
                ti.SaveAndReimport();
            }
        }

        // ───────────── 공용 그림 ─────────────

        static readonly Color Ink = new Color(0.04f, 0.03f, 0.04f, 1f);

        /// <summary>
        /// 픽셀 패널 9-slice (7×7, 테두리 3텍셀): 검은 외곽선(모서리 깎음) + border 1픽셀 + 안쪽 그림자 + body.
        /// border.a == 0이면 외곽선 + body만.
        /// </summary>
        public static HudPixelCanvas Panel(Color body, Color border)
        {
            var c = new HudPixelCanvas(7, 7);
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
            return c;
        }

        public static readonly Vector4 PanelBorder = new Vector4(3, 3, 3, 3);

        /// <summary>작은 알약 9-slice (3×3, 테두리 1텍셀, 모서리 깎음).</summary>
        public static HudPixelCanvas Pill(Color body, Color border)
        {
            var c = new HudPixelCanvas(3, 3);
            c.Set(1, 0, border); c.Set(1, 2, border); c.Set(0, 1, border); c.Set(2, 1, border);
            c.Set(1, 1, body);
            return c;
        }

        public static readonly Vector4 PillBorder = new Vector4(1, 1, 1, 1);

        /// <summary>부드러운 원형 빛 (32×32, 알파 4단계 + 디더, 흰색 — 틴트).</summary>
        public static HudPixelCanvas SoftGlow()
        {
            const int n = 32;
            var c = new HudPixelCanvas(n, n);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                a *= a;
                float level = Mathf.Floor(a * 4f + Bayer(x, y)) / 4f;
                if (level > 0f) c.Set(x, y, new Color(1f, 1f, 1f, Mathf.Min(level, 1f)));
            }
            return c;
        }

        /// <summary>
        /// Painter로 그린 그림을 (px-2)×(px-2)로 블록 평균해 줄이고 1픽셀 외곽선을 두른 px×px 픽셀 그림.
        /// </summary>
        public static HudPixelCanvas Pixelate(int size, Action<Painter> draw)
        {
            int inner = size - 2, block = 8, big = inner * block;
            var p = new Painter(big);
            draw(p);
            var src = p.Pixels;
            var c = new HudPixelCanvas(size, size);
            for (int by = 0; by < inner; by++)
            for (int bx = 0; bx < inner; bx++)
            {
                Color sum = Color.clear;
                float alpha = 0f;
                for (int y = 0; y < block; y++)
                for (int x = 0; x < block; x++)
                {
                    var q = src[(by * block + y) * big + bx * block + x];
                    sum += q * q.a;
                    alpha += q.a;
                }
                float cover = alpha / (block * block);
                if (cover < 0.45f) continue;
                var rgb = sum / alpha;
                c.Set(bx + 1, by + 1, new Color(rgb.r, rgb.g, rgb.b, 1f));
            }
            c.Outline(Ink);
            return c;
        }
    }
}
