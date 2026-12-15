using System;
using System.Collections.Generic;
using SlotRogue.Core;
using UnityEngine;

namespace SlotRogue.View
{
    /// <summary>
    /// 슬롯 머신 전용 머티리얼·텍스처·메쉬 캐시와 오브젝트 생성 헬퍼.
    /// 모든 머티리얼은 한 번만 만들고 재사용한다. 렌더러별 색/알파는 MaterialPropertyBlock(Tint)으로 바꾼다.
    /// 투명 오브젝트 그리는 순서는 renderQueue로 고정 (릴 띠 → 심볼 → 라인 → 셀 하이라이트 → 유리).
    /// </summary>
    static class SlotArt
    {
        public const int QueueBand = 2990;
        public const int QueueLine = 3008;
        public const int QueueCellGlow = 3011;
        public const int QueueCellFrame = 3012;
        public const int QueueGlass = 3020;
        public const int QueueFlash = 3025;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        static readonly Dictionary<SymbolType, Material> symbolMaterials = new Dictionary<SymbolType, Material>();

        // ───────────── 머티리얼 ─────────────

        public static void Tint(Renderer r, Color c)
        {
            block.Clear();
            block.SetColor(ColorId, c);
            r.SetPropertyBlock(block);
        }

        public static Material Symbol(SymbolType s)
        {
            if (symbolMaterials.TryGetValue(s, out var m) && m != null) return m;
            m = Materials.Unlit(Color.white, ProceduralArt.SymbolTexture(s));
            m.name = "SlotSymbol_" + s;
            symbolMaterials[s] = m;
            return m;
        }

        public static Material Lit(string key, Color color, float metallic, float smoothness) =>
            Cached("lit_" + key, () => Materials.Lit(color, metallic, smoothness));

        /// <summary>흰색 Unlit (Tint/정점색으로 색을 입힌다).</summary>
        public static Material Unlit => Cached("unlit", () => Materials.Unlit(Color.white));
        public static Material Band => Cached("band", () => Queue(Materials.Unlit(Color.white), QueueBand));
        public static Material Line => Cached("line", () => Queue(Materials.Unlit(Color.white, LineTexture()), QueueLine));
        public static Material LampGlow => Cached("lampGlow", () => Materials.Unlit(Color.white, ProceduralArt.SoftGlow.texture));
        public static Material CellGlow => Cached("cellGlow", () => Queue(Materials.Unlit(Color.white, ProceduralArt.SoftGlow.texture), QueueCellGlow));
        public static Material CellFrame => Cached("cellFrame", () => Queue(Materials.Unlit(Color.white, FrameTexture()), QueueCellFrame));
        public static Material Glass => Cached("glass", () => Queue(Materials.Unlit(Color.white, GlassTexture()), QueueGlass));
        public static Material Flash => Cached("flash", () => Queue(Materials.Unlit(Color.white, ProceduralArt.SoftGlow.texture), QueueFlash));
        public static Material Sign => Cached("sign", () => Materials.Unlit(Color.white, SignTexture()));

        static Material Queue(Material m, int queue)
        {
            m.renderQueue = queue;
            return m;
        }

        static Material Cached(string key, Func<Material> make)
        {
            if (materials.TryGetValue(key, out var m) && m != null) return m;
            m = make();
            m.name = "Slot_" + key;
            materials[key] = m;
            return m;
        }

        // ───────────── 오브젝트 ─────────────

        public static GameObject Prim(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 scale,
            Material material, Vector3 euler = default, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (!keepCollider) UnityEngine.Object.Destroy(go.GetComponent<Collider>());
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(euler);
            t.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        public static Renderer Box(Transform parent, string name, Vector3 pos, Vector3 size, Material material, Vector3 euler = default) =>
            Prim(PrimitiveType.Cube, parent, name, pos, size, material, euler).GetComponent<Renderer>();

        /// <summary>Unlit 쿼드 (앞면 = -z, 카메라 쪽). 그림자 없음.</summary>
        public static Renderer Quad(Transform parent, string name, Vector3 pos, Vector2 size, Material material, Vector3 euler = default)
        {
            var r = Prim(PrimitiveType.Quad, parent, name, pos, new Vector3(size.x, size.y, 1f), material, euler).GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        /// <summary>카메라를 정면으로 바라보는 쿼드 (발광 헤일로). 표면에 잘리지 않도록 카메라 쪽으로 pull만큼 당긴다.</summary>
        public static Renderer Billboard(Transform parent, string name, Vector3 localPos, float size, Material material, Vector3 cameraPos, float pull)
        {
            var r = Quad(parent, name, localPos, new Vector2(size, size), material);
            var t = r.transform;
            Vector3 toCam = (cameraPos - t.position).normalized;
            t.position += toCam * pull;
            t.rotation = Quaternion.LookRotation(-toCam, Vector3.up);
            return r;
        }

        // ───────────── 메쉬 ─────────────

        /// <summary>릴 띠: 축이 x인 원통의 앞쪽 호(±maxAngle). 정점색으로 가장자리를 어둡게(원통 음영).</summary>
        public static Mesh BandMesh(float halfWidth, float radius, float maxAngle, int segments, Color color)
        {
            var verts = new Vector3[(segments + 1) * 2];
            var colors = new Color[verts.Length];
            var uvs = new Vector2[verts.Length];
            var tris = new int[segments * 6];
            for (int i = 0; i <= segments; i++)
            {
                float a = Mathf.Lerp(-maxAngle, maxAngle, i / (float)segments) * Mathf.Deg2Rad;
                float y = Mathf.Sin(a) * radius, z = -Mathf.Cos(a) * radius;
                float shade = Shade(a * Mathf.Rad2Deg);
                var c = new Color(color.r * shade, color.g * shade, color.b * shade, 1f);
                verts[i * 2] = new Vector3(-halfWidth, y, z);
                verts[i * 2 + 1] = new Vector3(halfWidth, y, z);
                colors[i * 2] = colors[i * 2 + 1] = c;
                uvs[i * 2] = new Vector2(0f, i / (float)segments);
                uvs[i * 2 + 1] = new Vector2(1f, i / (float)segments);
            }
            for (int i = 0; i < segments; i++)
            {
                int a = i * 2;
                tris[i * 6 + 0] = a; tris[i * 6 + 1] = a + 2; tris[i * 6 + 2] = a + 1;
                tris[i * 6 + 3] = a + 1; tris[i * 6 + 4] = a + 2; tris[i * 6 + 5] = a + 3;
            }
            var mesh = new Mesh { name = "SlotReelBand", vertices = verts, colors = colors, uv = uvs, triangles = tris };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>원통 각도(도)에 따른 밝기: 정면 1, 가장자리로 갈수록 어둡게.</summary>
        public static float Shade(float angleDeg)
        {
            float c = Mathf.Max(0f, Mathf.Cos(angleDeg * Mathf.Deg2Rad));
            return 0.18f + 0.82f * Mathf.Pow(c, 1.6f);
        }

        // ───────────── 텍스처 ─────────────

        /// <summary>셀 하이라이트 테두리 (흰색 라운드 링 + 바깥 번짐).</summary>
        static Texture2D FrameTexture()
        {
            var p = new Painter(128);
            Func<Vector2, float> ring = q => Mathf.Abs(Sdf.Box(q, Vector2.zero, new Vector2(0.78f, 0.78f), 0.22f));
            p.Fill(q => ring(q) - 0.2f, new Color(1f, 1f, 1f, 0.16f));
            p.Fill(q => ring(q) - 0.11f, new Color(1f, 1f, 1f, 0.3f));
            p.Fill(q => ring(q) - 0.045f, Color.white);
            return p.ToTexture("SlotCellFrame");
        }

        /// <summary>당첨 라인: 가운데가 밝은 가로 줄.</summary>
        static Texture2D LineTexture()
        {
            var c = new SlotCanvas(128, 16);
            c.Fill(q => -1f, q =>
            {
                float v = 1f - Mathf.Abs(q.y);
                float edge = Mathf.Clamp01((c.Aspect - Mathf.Abs(q.x)) / 0.6f);
                return new Color(1f, 1f, 1f, Mathf.Clamp01(v * v * 1.4f) * edge);
            });
            return c.ToTexture("SlotLine");
        }

        /// <summary>유리 반사: 사선 하이라이트 두 줄.</summary>
        static Texture2D GlassTexture()
        {
            var p = new Painter(128);
            p.Fill(q => -1f, new Color(0.6f, 0.75f, 0.9f, 0.025f));
            p.Fill(q => Mathf.Abs(q.x * 0.55f + q.y * 0.83f - 0.45f) - 0.16f, new Color(1f, 1f, 1f, 0.07f));
            p.Fill(q => Mathf.Abs(q.x * 0.55f + q.y * 0.83f - 0.12f) - 0.035f, new Color(1f, 1f, 1f, 0.06f));
            p.Fill(q => Mathf.Abs(q.x * 0.55f + q.y * 0.83f + 0.55f) - 0.05f, new Color(1f, 1f, 1f, 0.04f));
            return p.ToTexture("SlotGlass");
        }

        /// <summary>상단 표지판: 버건디 판 + 놋쇠 테두리 + 금색 "JACKPOT" (선분 폰트).</summary>
        static Texture2D SignTexture()
        {
            var c = new SlotCanvas(576, 128);
            float ax = c.Aspect;
            c.Fill(q => Sdf.Box(q, Vector2.zero, new Vector2(ax - 0.04f, 0.96f), 0.3f),
                q => Color.Lerp(new Color(0.07f, 0.01f, 0.02f), new Color(0.2f, 0.03f, 0.05f), q.y * 0.5f + 0.5f));
            c.Fill(q => Mathf.Abs(Sdf.Box(q, Vector2.zero, new Vector2(ax - 0.16f, 0.82f), 0.24f)) - 0.045f, new Color(0.85f, 0.62f, 0.26f));

            var field = c.Sample(Letters("JACKPOT", 1.02f, 0.8f, 1.16f));
            const float stroke = 0.1f;
            c.FillField(field, stroke + 0.34f, q => new Color(1f, 0.45f, 0.12f, 0.12f));
            c.FillField(field, stroke + 0.18f, q => new Color(1f, 0.55f, 0.18f, 0.2f));
            c.FillField(field, stroke + 0.06f, q => new Color(0.06f, 0.01f, 0.01f, 1f));
            c.FillField(field, stroke, q => Color.Lerp(new Color(0.95f, 0.55f, 0.14f), new Color(1f, 0.95f, 0.62f), q.y * 0.5f + 0.5f));
            return c.ToTexture("SlotSign");
        }

        /// <summary>선분으로 만든 대문자 글자열의 거리 함수. pitch = 글자 간격, w/h = 글자 크기 (캔버스 단위).</summary>
        static Func<Vector2, float> Letters(string text, float pitch, float w, float h)
        {
            var segs = new List<Vector4>();
            float x0 = -(text.Length - 1) * pitch * 0.5f;
            for (int i = 0; i < text.Length; i++)
            {
                if (!Glyphs.TryGetValue(text[i], out var lines)) continue;
                float cx = x0 + i * pitch;
                foreach (var line in lines)
                    for (int k = 0; k + 3 < line.Length; k += 2)
                        segs.Add(new Vector4(cx + (line[k] - 0.5f) * w, (line[k + 1] - 0.5f) * h,
                            cx + (line[k + 2] - 0.5f) * w, (line[k + 3] - 0.5f) * h));
            }
            var arr = segs.ToArray();
            return q =>
            {
                float d = float.MaxValue;
                for (int i = 0; i < arr.Length; i++)
                {
                    var s = arr[i];
                    Vector2 a = new Vector2(s.x, s.y), b = new Vector2(s.z, s.w);
                    Vector2 pa = q - a, ba = b - a;
                    float t = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
                    d = Mathf.Min(d, (pa - ba * t).magnitude);
                }
                return d;
            };
        }

        /// <summary>글자 = 폴리라인 목록 (0..1 상자, y-up).</summary>
        static readonly Dictionary<char, float[][]> Glyphs = new Dictionary<char, float[][]>
        {
            { 'J', new[] { new[] { 0.3f, 1f, 0.9f, 1f }, new[] { 0.72f, 1f, 0.72f, 0.28f, 0.5f, 0f, 0.25f, 0f, 0.06f, 0.2f } } },
            { 'A', new[] { new[] { 0f, 0f, 0.5f, 1f, 1f, 0f }, new[] { 0.22f, 0.4f, 0.78f, 0.4f } } },
            { 'C', new[] { new[] { 0.95f, 0.82f, 0.72f, 1f, 0.3f, 1f, 0.05f, 0.76f, 0.05f, 0.24f, 0.3f, 0f, 0.72f, 0f, 0.95f, 0.18f } } },
            { 'K', new[] { new[] { 0.08f, 0f, 0.08f, 1f }, new[] { 0.92f, 1f, 0.08f, 0.42f }, new[] { 0.36f, 0.62f, 0.92f, 0f } } },
            { 'P', new[] { new[] { 0.08f, 0f, 0.08f, 1f, 0.68f, 1f, 0.92f, 0.85f, 0.92f, 0.6f, 0.68f, 0.45f, 0.08f, 0.45f } } },
            { 'O', new[] { new[] { 0.3f, 0f, 0.7f, 0f, 0.95f, 0.25f, 0.95f, 0.75f, 0.7f, 1f, 0.3f, 1f, 0.05f, 0.75f, 0.05f, 0.25f, 0.3f, 0f } } },
            { 'T', new[] { new[] { 0f, 1f, 1f, 1f }, new[] { 0.5f, 1f, 0.5f, 0f } } },
        };
    }

    /// <summary>
    /// 직사각 캔버스용 SDF 페인터 (ProceduralArt.Painter의 가로형). 좌표: y ∈ [-1, 1], x ∈ [-Aspect, Aspect].
    /// </summary>
    sealed class SlotCanvas
    {
        readonly int width, height;
        readonly Color[] px;

        public SlotCanvas(int width, int height)
        {
            this.width = width;
            this.height = height;
            px = new Color[width * height];
        }

        public float Aspect => (float)width / height;

        Vector2 Point(int x, int y) => new Vector2((x + 0.5f) / height * 2f - Aspect, (y + 0.5f) / height * 2f - 1f);

        /// <summary>거리장을 한 번 계산해 두고 FillField로 여러 번 칠한다 (무거운 SDF용).</summary>
        public float[] Sample(Func<Vector2, float> sdf)
        {
            var field = new float[px.Length];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                field[y * width + x] = sdf(Point(x, y));
            return field;
        }

        public void Fill(Func<Vector2, float> sdf, Func<Vector2, Color> color)
        {
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                var p = Point(x, y);
                Blend(y * width + x, sdf(p), color, p);
            }
        }

        public void Fill(Func<Vector2, float> sdf, Color color) => Fill(sdf, _ => color);

        /// <summary>field - offset &lt; 0 인 영역을 칠한다.</summary>
        public void FillField(float[] field, float offset, Func<Vector2, Color> color)
        {
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int i = y * width + x;
                Blend(i, field[i] - offset, color, Point(x, y));
            }
        }

        void Blend(int i, float d, Func<Vector2, Color> color, Vector2 p)
        {
            float pixel = 2f / height;
            float cover = Mathf.Clamp01(0.5f - d / pixel);
            if (cover <= 0f) return;
            var c = color(p);
            float a = cover * c.a;
            if (a <= 0f) return;
            ref Color dst = ref px[i];
            float outA = a + dst.a * (1f - a);
            Color rgb = (c * a + dst * dst.a * (1f - a)) / outA;
            dst = new Color(rgb.r, rgb.g, rgb.b, outA);
        }

        public Texture2D ToTexture(string name)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, true)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4,
            };
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }
    }
}
