using System;
using System.Collections.Generic;
using SlotRogue.Core;
using UnityEngine;

namespace SlotRogue.View
{
    /// <summary>
    /// 코드로 그린 임시 아트. 실제 그림으로 교체할 때는 이 클래스의 반환값만 바꾸면 된다.
    /// 모든 결과는 캐시되며, 텍스처는 128px(아이콘) / 64px(UI 기본형).
    /// </summary>
    public static class ProceduralArt
    {
        public const int IconSize = 128;

        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        static readonly Dictionary<SymbolType, Texture2D> symbolTextures = new Dictionary<SymbolType, Texture2D>();

        /// <summary>흰색 라운드 사각형 (9-slice). Image.color로 틴트.</summary>
        public static Sprite RoundedRect => Cached("rrect", () =>
        {
            var p = new Painter(64);
            p.Fill(q => Sdf.Box(q, Vector2.zero, new Vector2(0.98f, 0.98f), 0.45f), Color.white);
            return Sprite.Create(p.ToTexture("RoundedRect"), new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(20, 20, 20, 20));
        });

        /// <summary>흰색 원.</summary>
        public static Sprite Circle => Cached("circle", () =>
        {
            var p = new Painter(64);
            p.Fill(q => Sdf.Circle(q, Vector2.zero, 0.97f), Color.white);
            return ToSprite(p.ToTexture("Circle"));
        });

        /// <summary>가운데가 밝고 가장자리로 사라지는 원형 글로우 (발광/하이라이트용).</summary>
        public static Sprite SoftGlow => Cached("glow", () =>
        {
            const int n = 64;
            var tex = NewTexture(n, "SoftGlow");
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                px[y * n + x] = new Color(1f, 1f, 1f, a * a);
            }
            tex.SetPixels(px);
            tex.Apply();
            return ToSprite(tex);
        });

        public static Sprite SymbolIcon(SymbolType s) => Cached("sym_" + s, () => ToSprite(SymbolTexture(s)));

        /// <summary>심볼 아이콘 텍스처 (투명 배경). 3D 릴 면에 Materials.Unlit(Color.white, tex)로 붙이면 된다.</summary>
        public static Texture2D SymbolTexture(SymbolType s)
        {
            if (symbolTextures.TryGetValue(s, out var t)) return t;
            var p = new Painter(IconSize);
            DrawSymbol(p, s);
            t = p.ToTexture("Symbol_" + s);
            symbolTextures[s] = t;
            return t;
        }

        // ───────────── 심볼 그리기 ─────────────

        static readonly Color Outline = new Color(0.04f, 0.03f, 0.04f, 1f);
        const float OutlineWidth = 0.07f;

        static void DrawSymbol(Painter p, SymbolType s)
        {
            switch (s)
            {
                case SymbolType.Revolver: DrawBullet(p); break;
                case SymbolType.SteelChip: DrawChip(p, new Color(0.42f, 0.55f, 0.72f), new Color(0.86f, 0.9f, 0.96f), new Color(0.27f, 0.36f, 0.5f)); break;
                case SymbolType.BloodKnife: DrawKnife(p); break;
                case SymbolType.Joker: DrawJoker(p); break;
                case SymbolType.RussianRoulette: DrawCylinder(p); break;
                case SymbolType.GoldenChip: DrawChip(p, new Color(0.95f, 0.72f, 0.18f), new Color(0.55f, 0.08f, 0.08f), new Color(0.75f, 0.52f, 0.1f), true); break;
                case SymbolType.DoubleDown: DrawDoubleDown(p); break;
                case SymbolType.DealerEye: DrawEye(p); break;
            }
        }

        static void DrawBullet(Painter p)
        {
            Func<Vector2, float> tip = q => Sdf.Segment(q, new Vector2(0f, 0.02f), new Vector2(0f, 0.42f), 0.25f);
            Func<Vector2, float> casing = q => Sdf.Box(q, new Vector2(0f, -0.33f), new Vector2(0.27f, 0.36f), 0.03f);
            Func<Vector2, float> rim = q => Sdf.Box(q, new Vector2(0f, -0.72f), new Vector2(0.31f, 0.06f), 0.03f);
            p.Fill(q => Mathf.Min(tip(q), Mathf.Min(casing(q), rim(q))) - OutlineWidth, Outline);
            p.Fill(tip, new Color(0.78f, 0.42f, 0.22f));
            p.Fill(casing, new Color(0.88f, 0.68f, 0.26f));
            p.Fill(rim, new Color(0.66f, 0.48f, 0.16f));
            p.Fill(q => Sdf.Box(q, new Vector2(0f, -0.05f), new Vector2(0.27f, 0.025f), 0f), new Color(0.6f, 0.42f, 0.14f));
            p.Fill(q => Sdf.Segment(q, new Vector2(-0.12f, -0.55f), new Vector2(-0.12f, 0.45f), 0.045f), new Color(1f, 1f, 1f, 0.45f));
        }

        static void DrawChip(Painter p, Color body, Color notch, Color center, bool diamond = false)
        {
            p.Fill(q => Sdf.Circle(q, Vector2.zero, 0.9f), Outline);
            p.Fill(q => Sdf.Circle(q, Vector2.zero, 0.83f), body);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                var c = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.69f;
                p.Fill(q => Sdf.Box(Sdf.Rotate(q - c, -a), Vector2.zero, new Vector2(0.13f, 0.09f), 0.02f), notch);
            }
            p.Fill(q => Mathf.Abs(Sdf.Circle(q, Vector2.zero, 0.5f)) - 0.035f, notch);
            p.Fill(q => Sdf.Circle(q, Vector2.zero, 0.44f), center);
            if (diamond) p.Fill(q => Sdf.Rhombus(q, new Vector2(0.2f, 0.28f)), new Color(1f, 0.93f, 0.7f));
            else p.Fill(q => Sdf.Circle(q, new Vector2(-0.12f, 0.12f), 0.12f), new Color(1f, 1f, 1f, 0.25f));
        }

        static void DrawKnife(Painter p)
        {
            const float tilt = -0.6f; // 칼날이 오른쪽 위를 향하도록
            Func<Vector2, Vector2> local = q => Sdf.Rotate(q - new Vector2(0f, 0.05f), tilt);
            Func<Vector2, float> blade = q => Sdf.Triangle(local(q), new Vector2(-0.17f, -0.12f), new Vector2(0.17f, -0.12f), new Vector2(0f, 0.88f));
            Func<Vector2, float> guard = q => Sdf.Box(local(q), new Vector2(0f, -0.2f), new Vector2(0.34f, 0.06f), 0.03f);
            Func<Vector2, float> handle = q => Sdf.Box(local(q), new Vector2(0f, -0.52f), new Vector2(0.1f, 0.27f), 0.06f);
            p.Fill(q => Mathf.Min(blade(q), Mathf.Min(guard(q), handle(q))) - OutlineWidth, Outline);
            p.Fill(blade, new Color(0.83f, 0.85f, 0.9f));
            p.Fill(q => Mathf.Max(blade(q), 0.32f - local(q).y), new Color(0.72f, 0.06f, 0.09f));
            p.Fill(q => Mathf.Max(blade(q), local(q).x), new Color(1f, 1f, 1f, 0.25f));
            p.Fill(guard, new Color(0.35f, 0.34f, 0.4f));
            p.Fill(handle, new Color(0.36f, 0.12f, 0.1f));
            p.Fill(q => Sdf.Circle(q, new Vector2(0.52f, -0.42f), 0.08f) - 0.0f, new Color(0.72f, 0.06f, 0.09f));
            p.Fill(q => Sdf.Circle(q, new Vector2(0.62f, -0.66f), 0.055f), new Color(0.72f, 0.06f, 0.09f));
        }

        static void DrawJoker(Painter p)
        {
            Func<Vector2, float> star = q => Mathf.Min(Sdf.Rhombus(q, new Vector2(0.3f, 0.9f)), Sdf.Rhombus(q, new Vector2(0.9f, 0.3f)));
            Func<Vector2, float> starDiag = q => Mathf.Min(Sdf.Rhombus(Sdf.Rotate(q, Mathf.PI / 4f), new Vector2(0.18f, 0.6f)),
                Sdf.Rhombus(Sdf.Rotate(q, Mathf.PI / 4f), new Vector2(0.6f, 0.18f)));
            p.Fill(q => Mathf.Min(star(q), starDiag(q)) - OutlineWidth, Outline);
            p.Fill(starDiag, new Color(0.42f, 0.18f, 0.55f));
            p.Fill(star, new Color(0.68f, 0.34f, 0.9f));
            p.Fill(q => Sdf.Circle(q, Vector2.zero, 0.2f), Outline);
            p.Fill(q => Sdf.Circle(q, Vector2.zero, 0.15f), new Color(1f, 0.82f, 0.3f));
        }

        static void DrawCylinder(Painter p)
        {
            p.Fill(q => Sdf.Circle(q, Vector2.zero, 0.9f), Outline);
            p.Fill(q => Sdf.Circle(q, Vector2.zero, 0.84f), new Color(0.44f, 0.44f, 0.48f));
            p.Fill(q => Sdf.Circle(q, new Vector2(-0.2f, 0.2f), 0.6f) , new Color(1f, 1f, 1f, 0.06f));
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f + Mathf.PI / 2f;
                var c = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.5f;
                p.Fill(q => Sdf.Circle(q, c, 0.19f), new Color(0.1f, 0.1f, 0.12f));
                p.Fill(q => Sdf.Circle(q, c, 0.15f), i == 0 ? new Color(0.88f, 0.66f, 0.24f) : new Color(0.03f, 0.03f, 0.04f));
                if (i == 0) p.Fill(q => Sdf.Circle(q, c, 0.07f), new Color(0.62f, 0.4f, 0.15f));
            }
            p.Fill(q => Sdf.Circle(q, Vector2.zero, 0.13f), new Color(0.62f, 0.62f, 0.68f));
        }

        static void DrawDoubleDown(Painter p)
        {
            Func<Vector2, float> chevron(float y) => q => Mathf.Min(
                Sdf.Segment(q, new Vector2(-0.52f, y - 0.26f), new Vector2(0f, y + 0.2f), 0.13f),
                Sdf.Segment(q, new Vector2(0f, y + 0.2f), new Vector2(0.52f, y - 0.26f), 0.13f));
            var top = chevron(0.3f);
            var bottom = chevron(-0.28f);
            p.Fill(q => Mathf.Min(top(q), bottom(q)) - OutlineWidth, Outline);
            p.Fill(bottom, new Color(0.22f, 0.62f, 0.36f));
            p.Fill(top, new Color(0.42f, 0.95f, 0.58f));
        }

        static void DrawEye(Painter p)
        {
            Func<Vector2, float> eye = q => Mathf.Max(Sdf.Circle(q, new Vector2(0f, -0.55f), 1f), Sdf.Circle(q, new Vector2(0f, 0.55f), 1f));
            p.Fill(q => eye(q) - OutlineWidth, Outline);
            p.Fill(eye, new Color(0.9f, 0.92f, 0.88f));
            p.Fill(q => Mathf.Max(eye(q), Sdf.Circle(q, Vector2.zero, 0.36f)), Outline);
            p.Fill(q => Mathf.Max(eye(q), Sdf.Circle(q, Vector2.zero, 0.31f)), new Color(0.25f, 0.78f, 0.85f));
            p.Fill(q => Sdf.Circle(q, Vector2.zero, 0.14f), new Color(0.02f, 0.02f, 0.03f));
            p.Fill(q => Sdf.Circle(q, new Vector2(0.1f, 0.11f), 0.065f), Color.white);
        }

        // ───────────── 내부 유틸 ─────────────

        static Sprite Cached(string key, Func<Sprite> make)
        {
            if (sprites.TryGetValue(key, out var s) && s != null) return s;
            s = make();
            sprites[key] = s;
            return s;
        }

        static Sprite ToSprite(Texture2D tex) =>
            Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);

        internal static Texture2D NewTexture(int size, string name) =>
            new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4,
            };
    }

    /// <summary>정사각 캔버스에 SDF 도형을 안티앨리어싱으로 칠한다. 좌표는 [-1, 1], y-up.</summary>
    public sealed class Painter
    {
        readonly int size;
        readonly Color[] px;

        public Painter(int size)
        {
            this.size = size;
            px = new Color[size * size];
        }

        /// <summary>sdf(p) &lt; 0 인 영역을 color로 덮어 칠한다 (알파 합성).</summary>
        public void Fill(Func<Vector2, float> sdf, Color color)
        {
            float pixel = 2f / size;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                float a = Mathf.Clamp01(0.5f - sdf(p) / pixel) * color.a;
                if (a <= 0f) continue;
                ref Color dst = ref px[y * size + x];
                float outA = a + dst.a * (1f - a);
                Color rgb = (color * a + dst * dst.a * (1f - a)) / outA;
                dst = new Color(rgb.r, rgb.g, rgb.b, outA);
            }
        }

        public Texture2D ToTexture(string name)
        {
            var tex = ProceduralArt.NewTexture(size, name);
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }
    }

    /// <summary>2D 부호 거리 함수 모음 (음수 = 내부).</summary>
    public static class Sdf
    {
        public static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

        public static float Box(Vector2 p, Vector2 c, Vector2 half, float radius)
        {
            var d = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - half + new Vector2(radius, radius);
            var outside = new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude;
            return outside + Mathf.Min(Mathf.Max(d.x, d.y), 0f) - radius;
        }

        public static float Segment(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            var pa = p - a;
            var ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude - r;
        }

        public static float Triangle(Vector2 p, Vector2 p0, Vector2 p1, Vector2 p2)
        {
            Vector2 e0 = p1 - p0, e1 = p2 - p1, e2 = p0 - p2;
            Vector2 v0 = p - p0, v1 = p - p1, v2 = p - p2;
            Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
            Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
            Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));
            float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            Vector2 d = Vector2.Min(Vector2.Min(
                    new Vector2(Vector2.Dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                    new Vector2(Vector2.Dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
                new Vector2(Vector2.Dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
            return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
        }

        public static float Rhombus(Vector2 p, Vector2 b)
        {
            p = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y));
            Vector2 q = b - 2f * p;
            float h = Mathf.Clamp((q.x * b.x - q.y * b.y) / Vector2.Dot(b, b), -1f, 1f);
            float d = (p - 0.5f * new Vector2(b.x * (1f - h), b.y * (1f + h))).magnitude;
            return d * Mathf.Sign(p.x * b.y + p.y * b.x - b.x * b.y);
        }

        /// <summary>p를 angle(라디안)만큼 회전.</summary>
        public static Vector2 Rotate(Vector2 p, float angle)
        {
            float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            return new Vector2(c * p.x - s * p.y, s * p.x + c * p.y);
        }
    }
}
