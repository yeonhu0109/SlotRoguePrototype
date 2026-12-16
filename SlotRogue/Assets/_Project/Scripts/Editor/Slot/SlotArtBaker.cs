using System.Collections.Generic;
using System.IO;
using SlotRogue.Game;
using UnityEditor;
using UnityEngine;

namespace SlotRogue.EditorTools
{
    /// <summary>
    /// 슬롯 머신 픽셀 텍스처(PNG)·릴 띠 메쉬·머티리얼 에셋을 한 번 구워 저장한다 (에디터 전용).
    /// 결과: Art/Slot/Textures/*.png, Art/Slot/ReelBand.asset, Art/Slot/Materials/*.mat
    /// 다시 실행해도 같은 경로의 에셋을 덮어쓰므로 GUID(프리팹 참조)는 유지된다.
    /// 프로토타입 SlotArt(런타임 생성)를 그대로 옮긴 것.
    /// </summary>
    public static class SlotArtBaker
    {
        public const string ArtDir = "Assets/_Project/Art/Slot";
        public const string TexDir = ArtDir + "/Textures";
        public const string MatDir = ArtDir + "/Materials";
        public const string BandMeshPath = ArtDir + "/ReelBand.asset";

        // 투명 오브젝트 그리는 순서 (릴 띠 → 심볼(3000) → 라인 → 셀 하이라이트 → 유리 → 번쩍임)
        public const int QueueBand = 2990;
        public const int QueueLine = 3008;
        public const int QueueCellGlow = 3011;
        public const int QueueCellFrame = 3012;
        public const int QueueGlass = 3020;
        public const int QueueFlash = 3025;

        const string LitShader = "Universal Render Pipeline/Lit";
        const string UnlitShader = "Sprites/Default"; // 정점색·_Color·알파 블렌드, URP에서도 SRPDefaultUnlit로 그려진다

        public static string Tex(string name) => $"{TexDir}/{name}.png";
        public static string Mat(string name) => $"{MatDir}/{name}.mat";

        [MenuItem("SlotRogue/Slot/Bake Art (textures, mesh, materials)")]
        public static void BakeAll()
        {
            Directory.CreateDirectory(TexDir);
            Directory.CreateDirectory(MatDir);
            BakeTextures();
            BakeBandMesh();
            BakeMaterials();
            AssetDatabase.SaveAssets();
        }

        // ───────────── 텍스처 ─────────────

        static readonly string[] Tiled = { "SlotBody", "SlotBodyDark", "SlotFrame", "SlotBrass" };

        static void BakeTextures()
        {
            Write("SlotBody", PanelTexture(new Color(0.5f, 0.06f, 0.085f), new Color(0.3f, 0.03f, 0.05f), new Color(0.72f, 0.16f, 0.17f)));
            Write("SlotBodyDark", PanelTexture(new Color(0.17f, 0.025f, 0.035f), new Color(0.09f, 0.012f, 0.018f), new Color(0.3f, 0.06f, 0.07f)));
            Write("SlotFrame", PanelTexture(new Color(0.07f, 0.06f, 0.065f), new Color(0.03f, 0.025f, 0.03f), new Color(0.14f, 0.12f, 0.12f)));
            Write("SlotBrass", BrassTexture());
            Write("SlotCellFrame", FrameTexture());
            Write("SlotLine", LineTexture());
            Write("SlotGlass", GlassTexture());
            Write("SlotSign", SignTexture());
            Write("SoftGlow", SoftGlow());
            Write("RoundedRect", RoundedRect());
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 임포트 규칙(PixelArtImporter)은 Sprite·Point·Clamp. 3D 표면용은 반복, 9-slice용은 테두리 지정.
            foreach (var name in Tiled) Configure(name, ti => ti.wrapMode = TextureWrapMode.Repeat);
            Configure("RoundedRect", ti => ti.spriteBorder = new Vector4(2, 2, 2, 2));
        }

        static void Write(string name, SlotPixelCanvas canvas) => File.WriteAllBytes(Tex(name), canvas.EncodePng());

        static void Configure(string name, System.Action<TextureImporter> change)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(Tex(name));
            change(ti);
            ti.SaveAndReimport();
        }

        /// <summary>캐비닛 판넬: 바탕 + 디더 음영 + 1픽셀 이음매(어두운 테두리, 밝은 윗변).</summary>
        static SlotPixelCanvas PanelTexture(Color baseColor, Color dark, Color light)
        {
            var c = new SlotPixelCanvas(16, 16);
            c.Clear(baseColor);
            c.DitherGradientV(0, 0, 16, 16, dark, 0.55f, 0.05f);
            c.Frame(0, 0, 16, 16, dark);
            c.HLine(1, 14, 14, light);
            return c;
        }

        /// <summary>놋쇠: 위 밝은 줄, 아래 어두운 줄, 가운데 디더 반짝임.</summary>
        static SlotPixelCanvas BrassTexture()
        {
            var c = new SlotPixelCanvas(8, 8);
            c.Clear(Theme.Brass);
            c.HLine(0, 7, 7, new Color(1f, 0.92f, 0.6f));
            c.HLine(0, 7, 6, new Color(0.95f, 0.78f, 0.4f));
            c.Dither(0, 1, 8, 5, new Color(0.62f, 0.44f, 0.16f), 0.25f);
            c.HLine(0, 7, 0, new Color(0.4f, 0.26f, 0.08f));
            return c;
        }

        /// <summary>셀 하이라이트 테두리: 1픽셀 흰 테 + 안쪽 반투명 테.</summary>
        static SlotPixelCanvas FrameTexture()
        {
            var c = new SlotPixelCanvas(22, 20);
            c.Frame(0, 0, 22, 20, Color.white);
            c.Frame(1, 1, 20, 18, new Color(1f, 1f, 1f, 0.45f));
            c.Put(0, 0, Color.clear); c.Put(21, 0, Color.clear); c.Put(0, 19, Color.clear); c.Put(21, 19, Color.clear);
            return c;
        }

        /// <summary>당첨 라인: 가운데가 밝은 가로 줄 (끝은 계단식으로 흐려짐).</summary>
        static SlotPixelCanvas LineTexture()
        {
            var c = new SlotPixelCanvas(48, 5);
            float[] rows = { 0.2f, 0.6f, 1f, 0.6f, 0.2f };
            for (int y = 0; y < 5; y++)
            for (int x = 0; x < 48; x++)
            {
                int edge = Mathf.Min(x, 47 - x);
                float e = edge >= 3 ? 1f : (edge + 1) / 4f;
                c.Set(x, y, new Color(1f, 1f, 1f, rows[y] * e));
            }
            return c;
        }

        /// <summary>유리 반사: 아주 옅은 바탕 + 사선 1픽셀 하이라이트.</summary>
        static SlotPixelCanvas GlassTexture()
        {
            var c = new SlotPixelCanvas(48, 30);
            c.Clear(new Color(0.6f, 0.75f, 0.9f, 0.03f));
            for (int y = 0; y < 30; y++)
            {
                c.Set(30 - y + 8, y, new Color(1f, 1f, 1f, 0.09f));
                c.Set(31 - y + 8, y, new Color(1f, 1f, 1f, 0.09f));
                c.Set(44 - y + 8, y, new Color(1f, 1f, 1f, 0.06f));
            }
            return c;
        }

        /// <summary>가운데가 밝고 가장자리로 사라지는 원형 글로우. 알파를 4단계로 끊고 경계는 디더로 섞는다.</summary>
        static SlotPixelCanvas SoftGlow()
        {
            const int n = 32;
            var c = new SlotPixelCanvas(n, n);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                a *= a;
                float level = Mathf.Floor(a * 4f + SlotPixelCanvas.Bayer(x, y)) / 4f;
                if (level > 0f) c.Set(x, y, new Color(1f, 1f, 1f, Mathf.Min(level, 1f)));
            }
            return c;
        }

        /// <summary>UI 패널·버튼용 모서리 깎인 사각형 (9-slice 테두리 2).</summary>
        static SlotPixelCanvas RoundedRect()
        {
            var c = new SlotPixelCanvas(6, 6);
            c.Rect(1, 0, 4, 6, Color.white);
            c.Rect(0, 1, 6, 4, Color.white);
            return c;
        }

        /// <summary>상단 표지판: 버건디 판 + 놋쇠 테두리 + 금색 5×7 픽셀 글자 "JACKPOT".</summary>
        static SlotPixelCanvas SignTexture()
        {
            const int w = 56, h = 13;
            var c = new SlotPixelCanvas(w, h);
            c.Clear(new Color(0.12f, 0.015f, 0.03f));
            c.DitherGradientV(0, 0, w, h, new Color(0.26f, 0.04f, 0.06f), 0f, 0.6f);
            c.Frame(0, 0, w, h, new Color(0.85f, 0.62f, 0.26f));
            c.Frame(1, 1, w - 2, h - 2, new Color(0.35f, 0.2f, 0.06f));

            const string text = "JACKPOT";
            int x0 = (w - (text.Length * 6 - 1)) / 2, y0 = 3;
            var shadow = new Color(0.05f, 0.005f, 0.005f);
            var top = new Color(1f, 0.93f, 0.6f);
            var bottom = new Color(0.95f, 0.52f, 0.12f);
            for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < text.Length; i++)
            {
                var rows = Glyphs[text[i]];
                for (int gy = 0; gy < 7; gy++)
                for (int gx = 0; gx < 5; gx++)
                {
                    if (rows[gy][gx] != '#') continue;
                    int px = x0 + i * 6 + gx, py = y0 + 6 - gy;
                    if (pass == 0) c.Set(px + 1, py - 1, shadow);
                    else c.Set(px, py, Color.Lerp(top, bottom, gy / 6f));
                }
            }
            return c;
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

        // ───────────── 릴 띠 메쉬 ─────────────

        public const float BandHalfWidth = 0.19f;
        const float BandMaxAngle = 66f; // 보이는 각도(62°) + 여유
        const int BandSegments = 28;
        static readonly Color BandColor = new Color(0.9f, 0.85f, 0.76f);

        /// <summary>릴 띠: 축이 x인 원통의 앞쪽 호(±66°). 정점색으로 가장자리를 어둡게(원통 음영).</summary>
        static void BakeBandMesh()
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(BandMeshPath);
            bool create = mesh == null;
            if (create) mesh = new Mesh();
            mesh.Clear();
            mesh.name = "ReelBand";

            int segments = BandSegments;
            float radius = SlotReel.Radius;
            var verts = new Vector3[(segments + 1) * 2];
            var colors = new Color[verts.Length];
            var uvs = new Vector2[verts.Length];
            var tris = new int[segments * 6];
            for (int i = 0; i <= segments; i++)
            {
                float deg = Mathf.Lerp(-BandMaxAngle, BandMaxAngle, i / (float)segments);
                float a = deg * Mathf.Deg2Rad;
                float y = Mathf.Sin(a) * radius, z = -Mathf.Cos(a) * radius;
                float shade = SlotReel.Shade(deg);
                var col = new Color(BandColor.r * shade, BandColor.g * shade, BandColor.b * shade, 1f);
                verts[i * 2] = new Vector3(-BandHalfWidth, y, z);
                verts[i * 2 + 1] = new Vector3(BandHalfWidth, y, z);
                colors[i * 2] = colors[i * 2 + 1] = col;
                uvs[i * 2] = new Vector2(0f, i / (float)segments);
                uvs[i * 2 + 1] = new Vector2(1f, i / (float)segments);
            }
            for (int i = 0; i < segments; i++)
            {
                int a = i * 2;
                tris[i * 6 + 0] = a; tris[i * 6 + 1] = a + 2; tris[i * 6 + 2] = a + 1;
                tris[i * 6 + 3] = a + 1; tris[i * 6 + 4] = a + 2; tris[i * 6 + 5] = a + 3;
            }
            mesh.vertices = verts;
            mesh.colors = colors;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (create) AssetDatabase.CreateAsset(mesh, BandMeshPath);
            else EditorUtility.SetDirty(mesh);
        }

        // ───────────── 머티리얼 ─────────────

        static void BakeMaterials()
        {
            PixelLit("SlotBody", "SlotBody", new Vector2(2f, 2f), 0.3f, 0f);
            PixelLit("SlotBodyDark", "SlotBodyDark", Vector2.one, 0.25f, 0f);
            PixelLit("SlotFrame", "SlotFrame", Vector2.one, 0.3f, 0f);
            PixelLit("SlotBrass", "SlotBrass", Vector2.one, 0.5f, 0.4f);
            Lit("SlotInterior", new Color(0.015f, 0.012f, 0.014f), 0f, 0.1f);
            Lit("SlotHole", new Color(0.01f, 0.008f, 0.008f), 0f, 0.05f);
            Lit("SlotChrome", new Color(0.72f, 0.72f, 0.76f), 0.6f, 0.8f);
            Lit("SlotLeverBall", new Color(0.7f, 0.04f, 0.05f), 0.1f, 0.85f);

            Unlit("SlotUnlit", null, -1);
            Unlit("SlotSymbol", null, -1);
            Unlit("SlotBand", null, QueueBand);
            Unlit("SlotLine", "SlotLine", QueueLine);
            Unlit("SlotLampGlow", "SoftGlow", -1);
            Unlit("SlotCellGlow", "SoftGlow", QueueCellGlow);
            Unlit("SlotCellFrame", "SlotCellFrame", QueueCellFrame);
            Unlit("SlotGlass", "SlotGlass", QueueGlass);
            Unlit("SlotFlash", "SoftGlow", QueueFlash);
            Unlit("SlotSign", "SlotSign", -1);
        }

        static Material LoadOrCreate(string name, string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new System.InvalidOperationException($"셰이더 없음: {shaderName}");
            string path = Mat(name);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != shader) m.shader = shader;
            return m;
        }

        static void Lit(string name, Color color, float metallic, float smoothness)
        {
            var m = LoadOrCreate(name, LitShader);
            m.SetColor("_BaseColor", color);
            m.SetColor("_Color", color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            m.SetTexture("_BaseMap", null);
            m.SetTexture("_MainTex", null);
            EditorUtility.SetDirty(m);
        }

        /// <summary>픽셀 텍스처를 입힌 조명 머티리얼 (캐비닛 표면). tiling = 텍스처 반복 횟수.</summary>
        static void PixelLit(string name, string texture, Vector2 tiling, float smoothness, float metallic)
        {
            var m = LoadOrCreate(name, LitShader);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Tex(texture));
            m.SetColor("_BaseColor", Color.white);
            m.SetColor("_Color", Color.white);
            m.SetTexture("_BaseMap", tex);
            m.SetTexture("_MainTex", tex);
            m.SetTextureScale("_BaseMap", tiling);
            m.SetTextureScale("_MainTex", tiling);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
        }

        /// <summary>흰색 Unlit (Tint로 색을 입힌다). queue &lt; 0 이면 셰이더 기본(Transparent 3000).</summary>
        static void Unlit(string name, string texture, int queue)
        {
            var m = LoadOrCreate(name, UnlitShader);
            m.SetColor("_Color", Color.white);
            m.SetTexture("_MainTex", texture != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(Tex(texture)) : null);
            m.renderQueue = queue;
            EditorUtility.SetDirty(m);
        }
    }
}
