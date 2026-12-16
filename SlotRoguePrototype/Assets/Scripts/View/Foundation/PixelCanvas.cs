using UnityEngine;

namespace SlotRogue.View
{
    /// <summary>
    /// 저해상도 픽셀 그림판. 좌표는 텍셀 단위, (0,0) = 왼쪽 아래 (Unity 텍스처와 같음).
    /// 결과 스프라이트는 Point 필터 + PPU <see cref="SceneRig.PixelPPU"/>라서
    /// Image.SetNativeSize() 한 번이면 아트 1픽셀 = 캔버스 <see cref="SceneRig.PixelScale"/>단위로 맞는다.
    /// </summary>
    public sealed class PixelCanvas
    {
        public readonly int Width, Height;
        readonly Color[] px;

        public PixelCanvas(int width, int height)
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

        /// <summary>
        /// 순서 디더(4×4 Bayer). density 0~1 비율만큼 c를 찍는다. 그라데이션·조명 번짐을 픽셀답게 표현할 때.
        /// </summary>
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

        /// <summary>다른 텍스처(읽기 가능)의 영역을 (dx, dy)에 복사.</summary>
        public void Blit(Color[] src, int srcW, int srcH, int dx, int dy)
        {
            for (int y = 0; y < srcH; y++)
            for (int x = 0; x < srcW; x++)
                Set(dx + x, dy + y, src[y * srcW + x]);
        }

        public Texture2D ToTexture(string name)
        {
            var tex = NewPixelTexture(Width, Height, name);
            tex.SetPixels(px);
            tex.Apply(false, false);
            return tex;
        }

        /// <summary>border = 9-slice 테두리(텍셀, 왼·아래·오른·위).</summary>
        public Sprite ToSprite(string name, Vector4 border = default) => PixelSprite(ToTexture(name), border);

        // ───────────── 공용 ─────────────

        public static Texture2D NewPixelTexture(int w, int h, string name) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };

        /// <summary>텍스처 전체를 픽셀 스프라이트로.</summary>
        public static Sprite PixelSprite(Texture2D tex, Vector4 border = default) =>
            PixelSprite(tex, new Rect(0, 0, tex.width, tex.height), border);

        /// <summary>텍스처 일부(텍셀, 왼쪽 아래 기준)를 픽셀 스프라이트로.</summary>
        public static Sprite PixelSprite(Texture2D tex, Rect rect, Vector4 border = default)
        {
            var s = Sprite.Create(tex, rect, new Vector2(0.5f, 0.5f), SceneRig.PixelPPU, 0, SpriteMeshType.FullRect, border);
            s.name = tex.name;
            return s;
        }

        static readonly int[] BayerMatrix = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

        /// <summary>4×4 Bayer 임계값 [0,1).</summary>
        public static float Bayer(int x, int y) => (BayerMatrix[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;
    }
}
