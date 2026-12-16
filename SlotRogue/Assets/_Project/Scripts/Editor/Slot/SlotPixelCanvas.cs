using UnityEngine;

namespace SlotRogue.EditorTools
{
    /// <summary>
    /// 저해상도 픽셀 그림판 (에디터 전용, 슬롯 텍스처 굽기용). 좌표는 텍셀 단위, (0,0) = 왼쪽 아래.
    /// 프로토타입 PixelCanvas의 필요한 부분만 옮겼다.
    /// </summary>
    public sealed class SlotPixelCanvas
    {
        public readonly int Width, Height;
        readonly Color[] px;

        public SlotPixelCanvas(int width, int height)
        {
            Width = width;
            Height = height;
            px = new Color[width * height];
        }

        public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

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

        /// <summary>섞지 않고 덮어쓴다 (투명 구멍 내기).</summary>
        public void Put(int x, int y, Color c)
        {
            if (InBounds(x, y)) px[y * Width + x] = c;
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

        /// <summary>순서 디더(4×4 Bayer). density 0~1 비율만큼 c를 찍는다.</summary>
        public void Dither(int x, int y, int w, int h, Color c, float density)
        {
            for (int j = y; j < y + h; j++)
            for (int i = x; i < x + w; i++)
                if (density > Bayer(i, j)) Set(i, j, c);
        }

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

        /// <summary>4×4 Bayer 임계값 [0,1).</summary>
        public static float Bayer(int x, int y) => (BayerMatrix[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;
    }
}
