using UnityEngine;

namespace SlotRogue.EditorTools
{
    /// <summary>
    /// 저해상도 픽셀 그림판 (에디터 전용, 프로토타입 PixelCanvas 이식). 좌표는 텍셀, (0,0) = 왼쪽 아래.
    /// 상점 그림을 PNG로 한 번 굽는 데만 쓴다 (<see cref="ShopArtBaker"/>).
    /// </summary>
    public sealed class ShopPixelCanvas
    {
        public readonly int Width, Height;
        readonly Color[] px;

        public ShopPixelCanvas(int width, int height)
        {
            Width = width;
            Height = height;
            px = new Color[width * height];
        }

        public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

        public Color Get(int x, int y) => InBounds(x, y) ? px[y * Width + x] : Color.clear;

        /// <summary>한 점. 알파가 0이면 지우고(투명), 1 미만이면 아래 색과 섞는다.</summary>
        public void Set(int x, int y, Color c)
        {
            if (!InBounds(x, y)) return;
            ref Color dst = ref px[y * Width + x];
            if (c.a <= 0f) { dst = Color.clear; return; }
            if (c.a >= 1f || dst.a <= 0f) { dst = c; return; }
            float outA = c.a + dst.a * (1f - c.a);
            Color rgb = (c * c.a + dst * dst.a * (1f - c.a)) / outA;
            dst = new Color(rgb.r, rgb.g, rgb.b, outA);
        }

        public void Clear(Color c)
        {
            for (int i = 0; i < px.Length; i++) px[i] = c;
        }

        public void Rect(int x, int y, int w, int h, Color c)
        {
            for (int j = y; j < y + h; j++)
            for (int i = x; i < x + w; i++)
                Set(i, j, c);
        }

        public void Frame(int x, int y, int w, int h, Color c)
        {
            HLine(x, x + w - 1, y, c);
            HLine(x, x + w - 1, y + h - 1, c);
            VLine(x, y, y + h - 1, c);
            VLine(x + w - 1, y, y + h - 1, c);
        }

        public void HLine(int x0, int x1, int y, Color c) { for (int x = x0; x <= x1; x++) Set(x, y, c); }
        public void VLine(int x, int y0, int y1, Color c) { for (int y = y0; y <= y1; y++) Set(x, y, c); }

        /// <summary>순서 디더(4×4 Bayer). density 0~1 비율만큼 c를 찍는다.</summary>
        public void Dither(int x, int y, int w, int h, Color c, float density)
        {
            for (int j = y; j < y + h; j++)
            for (int i = x; i < x + w; i++)
                if (density > Bayer(i, j)) Set(i, j, c);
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

        /// <summary>불투명 픽셀 둘레(상하좌우 이웃)에 1픽셀 외곽선.</summary>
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

        public byte[] EncodePng()
        {
            var tex = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply(false, false);
            var bytes = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            return bytes;
        }

        static readonly int[] BayerMatrix = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

        static float Bayer(int x, int y) => (BayerMatrix[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;
    }
}
