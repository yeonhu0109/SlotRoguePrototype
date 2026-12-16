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
        static readonly Dictionary<SymbolType, Mesh> symbolMeshes = new Dictionary<SymbolType, Mesh>();

        // ───────────── 머티리얼 ─────────────

        public static void Tint(Renderer r, Color c)
        {
            block.Clear();
            block.SetColor(ColorId, c);
            r.SetPropertyBlock(block);
        }

        /// <summary>
        /// 심볼 면 머티리얼: 픽셀 아이콘(<see cref="ProceduralArt.SymbolIcon"/>)의 텍스처, Point 필터.
        /// 아이콘이 아틀라스 일부일 수 있어 UV는 <see cref="SymbolMesh"/>로 맞춘다 (Sprites/Default는 _MainTex_ST를 안 씀).
        /// </summary>
        public static Material Symbol(SymbolType s)
        {
            if (symbolMaterials.TryGetValue(s, out var m) && m != null) return m;
            var tex = ProceduralArt.SymbolIcon(s).texture;
            tex.filterMode = FilterMode.Point;
            m = Materials.Unlit(Color.white, tex);
            m.name = "SlotSymbol_" + s;
            symbolMaterials[s] = m;
            return m;
        }

        /// <summary>심볼 아이콘의 textureRect를 UV로 쓰는 단위 쿼드 (Unity 기본 Quad와 같은 모양).</summary>
        public static Mesh SymbolMesh(SymbolType s)
        {
            if (symbolMeshes.TryGetValue(s, out var mesh) && mesh != null) return mesh;
            var sprite = ProceduralArt.SymbolIcon(s);
            var r = sprite.textureRect;
            float w = sprite.texture.width, h = sprite.texture.height;
            float u0 = r.xMin / w, u1 = r.xMax / w, v0 = r.yMin / h, v1 = r.yMax / h;
            mesh = new Mesh
            {
                name = "SlotSymbolQuad_" + s,
                vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) },
                uv = new[] { new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u0, v1), new Vector2(u1, v1) },
                triangles = new[] { 0, 3, 1, 3, 0, 2 },
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            symbolMeshes[s] = mesh;
            return mesh;
        }

        public static Material Lit(string key, Color color, float metallic, float smoothness) =>
            Cached("lit_" + key, () => Materials.Lit(color, metallic, smoothness));

        /// <summary>픽셀 텍스처 조명 머티리얼 (캐비닛 표면). tiling = 텍스처 반복 횟수.</summary>
        public static Material Pixel(string key, Func<Texture2D> texture, Vector2 tiling, float smoothness = 0.15f, float metallic = 0f) =>
            Cached("px_" + key, () => Materials.PixelLit(texture(), Color.white, tiling, smoothness, metallic));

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

        // ───────────── 텍스처 (저해상도 픽셀, Point 필터) ─────────────

        /// <summary>캐비닛 판넬: 바탕 + 디더 음영 + 1픽셀 이음매(어두운 테두리, 밝은 윗변).</summary>
        public static Texture2D PanelTexture(string name, Color baseColor, Color dark, Color light)
        {
            var c = new PixelCanvas(16, 16);
            c.Clear(baseColor);
            c.DitherGradientV(0, 0, 16, 16, dark, 0.55f, 0.05f);
            c.Frame(0, 0, 16, 16, dark);
            c.HLine(1, 14, 14, light);
            return c.ToTexture(name);
        }

        /// <summary>놋쇠: 위 밝은 줄, 아래 어두운 줄, 가운데 디더 반짝임.</summary>
        public static Texture2D BrassTexture()
        {
            var c = new PixelCanvas(8, 8);
            c.Clear(Theme.Brass);
            c.HLine(0, 7, 7, new Color(1f, 0.92f, 0.6f));
            c.HLine(0, 7, 6, new Color(0.95f, 0.78f, 0.4f));
            c.Dither(0, 1, 8, 5, new Color(0.62f, 0.44f, 0.16f), 0.25f);
            c.HLine(0, 7, 0, new Color(0.4f, 0.26f, 0.08f));
            return c.ToTexture("SlotBrass");
        }

        /// <summary>셀 하이라이트 테두리: 1픽셀 흰 테 + 안쪽 반투명 테.</summary>
        static Texture2D FrameTexture()
        {
            var c = new PixelCanvas(22, 20);
            c.Frame(0, 0, 22, 20, Color.white);
            c.Frame(1, 1, 20, 18, new Color(1f, 1f, 1f, 0.45f));
            c.Set(0, 0, Color.clear); c.Set(21, 0, Color.clear); c.Set(0, 19, Color.clear); c.Set(21, 19, Color.clear);
            return c.ToTexture("SlotCellFrame");
        }

        /// <summary>당첨 라인: 가운데가 밝은 가로 줄 (끝은 계단식으로 흐려짐).</summary>
        static Texture2D LineTexture()
        {
            var c = new PixelCanvas(48, 5);
            float[] rows = { 0.2f, 0.6f, 1f, 0.6f, 0.2f };
            for (int y = 0; y < 5; y++)
            for (int x = 0; x < 48; x++)
            {
                int edge = Mathf.Min(x, 47 - x);
                float e = edge >= 3 ? 1f : (edge + 1) / 4f;
                c.Set(x, y, new Color(1f, 1f, 1f, rows[y] * e));
            }
            return c.ToTexture("SlotLine");
        }

        /// <summary>유리 반사: 아주 옅은 바탕 + 사선 1픽셀 하이라이트.</summary>
        static Texture2D GlassTexture()
        {
            var c = new PixelCanvas(48, 30);
            c.Clear(new Color(0.6f, 0.75f, 0.9f, 0.03f));
            for (int y = 0; y < 30; y++)
            {
                c.Set(30 - y + 8, y, new Color(1f, 1f, 1f, 0.09f));
                c.Set(31 - y + 8, y, new Color(1f, 1f, 1f, 0.09f));
                c.Set(44 - y + 8, y, new Color(1f, 1f, 1f, 0.06f));
            }
            return c.ToTexture("SlotGlass");
        }

        /// <summary>상단 표지판: 버건디 판 + 놋쇠 테두리 + 금색 5×7 픽셀 글자 "JACKPOT".</summary>
        static Texture2D SignTexture()
        {
            const int w = 56, h = 13;
            var c = new PixelCanvas(w, h);
            c.Clear(new Color(0.12f, 0.015f, 0.03f));
            c.DitherGradientV(0, 0, w, h, new Color(0.26f, 0.04f, 0.06f), 0f, 0.6f);
            c.Frame(0, 0, w, h, new Color(0.85f, 0.62f, 0.26f));
            c.Frame(1, 1, w - 2, h - 2, new Color(0.35f, 0.2f, 0.06f));

            const string text = "JACKPOT";
            int x0 = (w - (text.Length * 6 - 1)) / 2, y0 = 3;
            var shadow = new Color(0.05f, 0.005f, 0.005f);
            var top = new Color(1f, 0.93f, 0.6f);
            var bottom = new Color(0.95f, 0.52f, 0.12f);
            for (int i = 0; i < text.Length; i++)
            {
                var rows = Glyphs[text[i]];
                for (int gy = 0; gy < 7; gy++)
                for (int gx = 0; gx < 5; gx++)
                {
                    if (rows[gy][gx] != '#') continue;
                    int px = x0 + i * 6 + gx, py = y0 + 6 - gy;
                    c.Set(px + 1, py - 1, shadow);
                }
            }
            for (int i = 0; i < text.Length; i++)
            {
                var rows = Glyphs[text[i]];
                for (int gy = 0; gy < 7; gy++)
                for (int gx = 0; gx < 5; gx++)
                {
                    if (rows[gy][gx] != '#') continue;
                    c.Set(x0 + i * 6 + gx, y0 + 6 - gy, Color.Lerp(top, bottom, gy / 6f));
                }
            }
            return c.ToTexture("SlotSign");
        }

        /// <summary>5×7 픽셀 글자 (위 행부터).</summary>
        static readonly Dictionary<char, string[]> Glyphs = new Dictionary<char, string[]>
        {
            { 'J', new[] { "..###", "...#.", "...#.", "...#.", "...#.", "#..#.", ".##.." } },
            { 'A', new[] { ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" } },
            { 'C', new[] { ".###.", "#...#", "#....", "#....", "#....", "#...#", ".###." } },
            { 'K', new[] { "#...#", "#..#.", "#.#..", "##...", "#.#..", "#..#.", "#...#" } },
            { 'P', new[] { "####.", "#...#", "#...#", "####.", "#....", "#....", "#...." } },
            { 'O', new[] { ".###.", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." } },
            { 'T', new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.." } },
        };
    }
}
