using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SlotRogue.EditorTools
{
    /// <summary>
    /// 테이블 모듈 아트를 한 번 구워 에셋으로 저장한다 (구운 PNG·머티리얼이 원본, 런타임 생성 없음).
    ///   Art/Table/Textures  : 표면 텍스처 (펠트·나무·가죽·벽돌·판넬·바닥, Repeat) + 발광 텍스처 (빛기둥·후광·네온·펠트 장식선)
    ///   Art/Table/Sprites   : 딜러 대체 프레임 4장, 방어막, 불꽃, 1픽셀 (Sprite, PPU 100/6)
    ///   Art/Table/Materials : URP Lit(표면) / Sprites/Default(발광·반투명, 스프라이트)
    /// 320×180에서 가는 선은 사라지므로 굵은 무늬 + 4×4 Bayer 디더로 그린다 (프로토타입 TableArt와 같은 그림).
    /// 다시 실행해도 같은 경로에 덮어쓰므로 GUID(프리팹 참조)는 유지된다.
    /// </summary>
    public static class TableArtBaker
    {
        public const string ArtDir = "Assets/_Project/Art/Table";
        public const string TextureDir = ArtDir + "/Textures";
        public const string SpriteDir = ArtDir + "/Sprites";
        public const string MaterialDir = ArtDir + "/Materials";

        public const int DealerWidth = 30, DealerHeight = 39, DealerFrames = 4;

        /// <summary>펠트 장식선 텍스처가 덮는 테이블 면 (x0, z0, x1, z1)과 해상도 (px/m).</summary>
        public static readonly Rect FeltArea = Rect.MinMaxRect(-3.1f, -1.6f, 3.1f, 2.05f);
        const float FeltLinePpm = 40f;
        public static readonly Vector2 PlayerRing = new Vector2(0f, -0.6f);   // (x, z)
        public static readonly Vector2 PotRing = new Vector2(1.7f, 0.7f);

        // ── 팔레트 ──
        static readonly Color Teal = new Color(0.2f, 0.85f, 0.8f);
        static readonly Color NeonRed = new Color(1f, 0.2f, 0.25f);
        static readonly Color FeltC = new Color(0.07f, 0.3f, 0.21f);
        static readonly Color FeltDarkC = new Color(0.03f, 0.17f, 0.12f);
        static readonly Color FeltLight = new Color(0.11f, 0.4f, 0.28f);
        static readonly Color Wood = new Color(0.36f, 0.17f, 0.08f);
        static readonly Color WoodDark = new Color(0.2f, 0.08f, 0.04f);
        static readonly Color WoodHi = new Color(0.5f, 0.26f, 0.12f);

        static Color A(Color c, float a) => new Color(c.r, c.g, c.b, a);

        [MenuItem("SlotRogue/Table/Bake Art")]
        public static void BakeAll()
        {
            Directory.CreateDirectory(TextureDir);
            Directory.CreateDirectory(SpriteDir);
            Directory.CreateDirectory(MaterialDir);
            BakeTextures();
            BakeSprites();
            AssetDatabase.SaveAssets();
        }

        // ───────────── 텍스처 ─────────────

        static void BakeTextures()
        {
            Surface("Felt", 16, 16, pc =>
            {
                pc.Clear(FeltC);
                var rng = new System.Random(3);
                for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    float n = (float)rng.NextDouble();
                    if (n * 0.55f > Px.Bayer(x, y) + 0.3f) pc.Set(x, y, FeltDarkC);
                    else if (n > 0.93f) pc.Set(x, y, FeltLight);
                }
            });

            Surface("Wood", 16, 16, pc =>
            {
                pc.Clear(Wood);
                for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                    if (Mathf.Sin(y * 1.7f + Mathf.Sin(x * 0.5f) * 1.2f) > 0.6f) pc.Set(x, y, WoodHi);
                pc.HLine(0, 15, 0, WoodDark);
                pc.HLine(0, 15, 8, WoodDark);
                pc.Set(5, 4, WoodDark);
                pc.Set(12, 12, WoodDark);
            });

            Surface("Leather", 8, 8, pc =>
            {
                pc.Clear(new Color(0.3f, 0.1f, 0.07f));
                pc.Dither(0, 0, 8, 8, new Color(0.18f, 0.05f, 0.04f), 0.3f);
                pc.Set(2, 5, new Color(0.42f, 0.16f, 0.1f));
                pc.Set(6, 1, new Color(0.42f, 0.16f, 0.1f));
            });

            // 어두운 벽돌 32×32 (벽돌 16×8, 엇갈림). 줄눈은 2픽셀로 굵게.
            Surface("Brick", 32, 32, pc =>
            {
                pc.Clear(new Color(0.06f, 0.045f, 0.045f));
                var rng = new System.Random(11);
                for (int row = 0; row < 4; row++)
                {
                    int y0 = row * 8, shift = row % 2 == 0 ? 0 : 8;
                    for (int b = -1; b < 2; b++)
                    {
                        int x0 = b * 16 + shift;
                        float v = 0.75f + (float)rng.NextDouble() * 0.5f;
                        var c = new Color(0.24f * v, 0.085f * v, 0.07f * v);
                        for (int y = y0 + 2; y < y0 + 8; y++)
                        for (int x = x0 + 2; x < x0 + 16; x++)
                        {
                            int wx = ((x % 32) + 32) % 32;
                            pc.Set(wx, y, c);
                            if (y < y0 + 4 && Px.Bayer(wx, y) < 0.4f) pc.Set(wx, y, new Color(c.r * 0.7f, c.g * 0.7f, c.b * 0.7f));
                        }
                    }
                }
            });

            Surface("Panel", 16, 16, pc =>
            {
                pc.Clear(new Color(0.12f, 0.05f, 0.03f));
                pc.Rect(2, 2, 12, 12, new Color(0.2f, 0.09f, 0.05f));
                pc.HLine(2, 13, 13, new Color(0.3f, 0.15f, 0.08f));
                pc.VLine(2, 2, 13, new Color(0.26f, 0.12f, 0.06f));
                pc.Dither(3, 3, 10, 9, new Color(0.15f, 0.06f, 0.035f), 0.35f);
            });

            Surface("Floor", 16, 16, pc =>
            {
                var a = new Color(0.2f, 0.06f, 0.06f);
                var b = new Color(0.07f, 0.055f, 0.06f);
                for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                    pc.Set(x, y, ((x / 8) + (y / 8)) % 2 == 0 ? a : b);
                pc.Dither(0, 0, 16, 16, new Color(0.03f, 0.025f, 0.025f), 0.18f);
            });

            // 빛기둥 96×80: 위가 좁고 아래로 퍼지는 디더 알파
            Glow("Beam", 96, 80, pc =>
            {
                for (int y = 0; y < 80; y++)
                {
                    float v = (y + 0.5f) / 80f;
                    float half = Mathf.Lerp(48f, 10f, v);
                    for (int x = 0; x < 96; x++)
                    {
                        float edge = 1f - Mathf.Abs(x + 0.5f - 48f) / half;
                        float d = Mathf.Clamp01(edge * 1.6f) * Mathf.Lerp(0.3f, 1f, v);
                        if (d > Px.Bayer(x, y)) pc.Set(x, y, Color.white);
                    }
                }
            });

            // 둥근 빛 8×8 (전구·불씨 후광·먼지·연기)
            Glow("Glow", 8, 8, pc =>
            {
                for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                {
                    float dx = (x + 0.5f - 4f) / 4f, dy = (y + 0.5f - 4f) / 4f;
                    float d = 1f - Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > 0.5f) pc.Set(x, y, Color.white);
                    else if (d > 0f && d * 2f > Px.Bayer(x, y)) pc.Set(x, y, A(Color.white, 0.6f));
                }
            });

            // 네온 간판 26×12: 청록 테두리 + 붉은 하트·다이아·하트
            Glow("Neon", 26, 12, pc =>
            {
                pc.Frame(0, 0, 26, 12, Teal);
                pc.Frame(1, 1, 24, 10, A(Teal, 0.3f));
                Heart(pc, 3, 3, NeonRed);
                for (int j = -3; j <= 3; j++) { int h = 2 - Mathf.Abs(j) * 2 / 3; pc.HLine(13 - h, 13 + h, 6 + j, NeonRed); }
                Heart(pc, 18, 3, NeonRed);
            });

            // 펠트 장식선: 딜러 쪽 호 두 줄 + 베팅 원 두 개 (흰색, 머티리얼 색으로 놋쇠빛)
            int w = Mathf.RoundToInt(FeltArea.width * FeltLinePpm), h = Mathf.RoundToInt(FeltArea.height * FeltLinePpm);
            Glow("FeltLines", w, h, pc =>
            {
                var arcCenter = new Vector2(0f, 2.35f);
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var p = new Vector2(FeltArea.xMin + (x + 0.5f) / FeltLinePpm, FeltArea.yMin + (y + 0.5f) / FeltLinePpm);
                    if (Arc(p, arcCenter, 2.15f, 2.22f, 192f, 348f)) pc.Set(x, y, A(Color.white, 0.55f));
                    else if (Arc(p, arcCenter, 2.48f, 2.53f, 194f, 346f)) pc.Set(x, y, A(Color.white, 0.3f));
                    else if (Arc(p, PlayerRing, 0.34f, 0.39f, 0f, 360f) || Arc(p, PotRing, 0.34f, 0.39f, 0f, 360f)) pc.Set(x, y, A(Color.white, 0.55f));
                }
            });
        }

        /// <summary>점 p(x,z)가 반지름 r0~r1, 각도 a0~a1(+x 기준 반시계, 위에서 볼 때) 고리 안인가. 최소 2픽셀 두께.</summary>
        static bool Arc(Vector2 p, Vector2 c, float r0, float r1, float a0, float a1)
        {
            var d = p - c;
            float r = d.magnitude;
            float pad = Mathf.Max(0f, (2f / FeltLinePpm - (r1 - r0)) * 0.5f);
            if (r < r0 - pad || r > r1 + pad) return false;
            float a = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            if (a < 0f) a += 360f;
            return a >= a0 && a <= a1;
        }

        static void Heart(Px pc, int x, int y, Color c)
        {
            string[] rows = { ".X.X.", "XXXXX", "XXXXX", ".XXX.", "..X.." };
            for (int j = 0; j < rows.Length; j++)
            for (int i = 0; i < 5; i++)
                if (rows[j][i] == 'X') pc.Set(x + i, y + rows.Length - 1 - j, c);
        }

        // ───────────── 스프라이트 ─────────────

        static void BakeSprites()
        {
            for (int f = 0; f < DealerFrames; f++)
            {
                int frame = f;
                SpritePng($"DealerFallback_{f}", DealerWidth, DealerHeight, pc => DealerFallback(pc, frame));
            }

            // 방어 시 딜러 뒤에 뜨는 청록 디더 후광 (40×44)
            SpritePng("DealerBarrier", 40, 44, pc =>
            {
                for (int y = 0; y < 44; y++)
                for (int x = 0; x < 40; x++)
                {
                    float dx = (x + 0.5f - 20f) / 20f, dy = (y + 0.5f - 22f) / 22f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r > 1f) continue;
                    if (r > 0.88f) pc.Set(x, y, A(Teal, 0.9f));
                    else if (r * r * 0.7f > Px.Bayer(x, y)) pc.Set(x, y, A(Teal, 0.45f));
                }
            });

            // 카드 태울 때 손 위 불꽃 (7×10)
            SpritePng("DealerBurn", 7, 10, pc =>
            {
                string[] rows = { "...Y...", "..YY...", "..YOY..", ".YOOY..", ".YORYY.", "YORROY.", "YORROOY", "YORRROY", ".YORRY.", "..YYY.." };
                var map = new Dictionary<char, Color>
                {
                    { 'Y', new Color(1f, 0.85f, 0.3f) }, { 'O', new Color(1f, 0.5f, 0.1f) }, { 'R', new Color(0.9f, 0.15f, 0.05f) },
                };
                for (int j = 0; j < rows.Length; j++)
                for (int i = 0; i < 7; i++)
                    if (map.TryGetValue(rows[j][i], out var c)) pc.Set(i, rows.Length - 1 - j, c);
            });

            SpritePng("Pixel", 1, 1, pc => pc.Set(0, 0, Color.white));
        }

        /// <summary>외부 아트가 없을 때의 딜러 실루엣 (30×39, 기본 프레임과 같은 비율·눈 위치). 1~3은 입을 벌린 말하기 프레임.</summary>
        static void DealerFallback(Px pc, int frame)
        {
            var suit = new Color(0.05f, 0.05f, 0.06f);
            var skin = new Color(0.9f, 0.68f, 0.45f);
            var shirt = new Color(0.92f, 0.9f, 0.86f);
            var mouth = new Color(1f, 0.33f, 0.33f);
            pc.Rect(0, 0, 29, 15, suit);
            pc.Rect(1, 15, 26, 4, suit);
            pc.Rect(4, 19, 21, 3, suit);
            pc.Rect(11, 13, 5, 10, shirt);
            pc.Rect(12, 24, 3, 2, new Color(0.7f, 0.1f, 0.1f));   // 나비넥타이
            pc.Rect(10, 26, 7, 8, skin);
            pc.Rect(9, 30, 9, 4, skin);
            pc.Rect(10, 34, 7, 5, suit);                          // 머리카락
            pc.Set(12, 33, new Color(0f, 0.75f, 1f));
            pc.Set(16, 33, new Color(0f, 0.75f, 1f));
            switch (frame)
            {
                case 0: pc.HLine(12, 14, 28, mouth); break;
                case 2: pc.Rect(12, 27, 3, 2, new Color(0.35f, 0.05f, 0.05f)); pc.HLine(12, 14, 28, mouth); break;
                default: pc.Rect(12, 27, 3, 2, new Color(0.35f, 0.05f, 0.05f)); pc.HLine(12, 14, 29, mouth); break;
            }
        }

        // ───────────── 저장 ─────────────

        static void Surface(string name, int w, int h, Action<Px> draw) =>
            Save($"{TextureDir}/{name}.png", w, h, draw, TextureImporterType.Default, TextureWrapMode.Repeat);

        static void Glow(string name, int w, int h, Action<Px> draw) =>
            Save($"{TextureDir}/{name}.png", w, h, draw, TextureImporterType.Default, TextureWrapMode.Clamp);

        static void SpritePng(string name, int w, int h, Action<Px> draw) =>
            Save($"{SpriteDir}/{name}.png", w, h, draw, TextureImporterType.Sprite, TextureWrapMode.Clamp);

        static void Save(string path, int w, int h, Action<Px> draw, TextureImporterType type, TextureWrapMode wrap)
        {
            var pc = new Px(w, h);
            draw(pc);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(pc.Pixels);
            tex.Apply(false, false);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            // PixelArtImporter가 처음 임포트 때 Sprite·Point·무압축으로 맞춘다. 표면 텍스처는 Default + Repeat로 바꾼다.
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            bool changed = false;
            if (ti.textureType != type) { ti.textureType = type; changed = true; }
            if (type == TextureImporterType.Sprite && !Mathf.Approximately(ti.spritePixelsPerUnit, 100f / 6f)) { ti.spritePixelsPerUnit = 100f / 6f; changed = true; }
            if (ti.wrapMode != wrap) { ti.wrapMode = wrap; changed = true; }
            if (ti.filterMode != FilterMode.Point) { ti.filterMode = FilterMode.Point; changed = true; }
            if (ti.mipmapEnabled) { ti.mipmapEnabled = false; changed = true; }
            if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; changed = true; }
            if (changed) ti.SaveAndReimport();
        }

        public static Texture2D TextureAsset(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureDir}/{name}.png");
        public static Sprite SpriteAsset(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteDir}/{name}.png");

        // ───────────── 머티리얼 ─────────────

        /// <summary>URP Lit 머티리얼 (같은 이름이면 덮어써서 GUID 유지).</summary>
        public static Material Lit(string name, Color color, float metallic = 0f, float smoothness = 0.3f, string texture = null, Vector2 tiling = default)
        {
            var m = MaterialAsset(name, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            var tex = texture != null ? TextureAsset(texture) : null;
            m.SetTexture("_BaseMap", tex);
            m.SetTextureScale("_BaseMap", tiling == default ? Vector2.one : tiling);
            if (m.HasProperty("_MainTex"))
            {
                m.SetTexture("_MainTex", tex);
                m.SetTextureScale("_MainTex", tiling == default ? Vector2.one : tiling);
            }
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// 발광·반투명 머티리얼 (Sprites/Default: 조명 무시, 알파 블렌드, 양면, 깊이 테스트만).
        /// 스프라이트 렌더러(딜러)도 이것을 쓴다 — URP Universal Renderer에서 SRPDefaultUnlit 패스로 그려진다.
        /// </summary>
        public static Material Unlit(string name, Color color, string texture = null)
        {
            var m = MaterialAsset(name, "Sprites/Default");
            m.SetColor("_Color", color);
            m.SetTexture("_MainTex", texture != null ? TextureAsset(texture) : null);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material MaterialAsset(string name, string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException($"셰이더 없음: {shaderName}");
            string path = $"{MaterialDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != shader) m.shader = shader;
            return m;
        }

        // ───────────── 픽셀 그림판 (왼쪽 아래 원점) ─────────────

        public sealed class Px
        {
            public readonly int Width, Height;
            public readonly Color[] Pixels;

            public Px(int w, int h)
            {
                Width = w;
                Height = h;
                Pixels = new Color[w * h];
            }

            public void Set(int x, int y, Color c)
            {
                if (x < 0 || y < 0 || x >= Width || y >= Height || c.a <= 0f) return;
                ref Color dst = ref Pixels[y * Width + x];
                if (c.a >= 1f || dst.a <= 0f) { dst = c; return; }
                float outA = c.a + dst.a * (1f - c.a);
                Color rgb = (c * c.a + dst * dst.a * (1f - c.a)) / outA;
                dst = new Color(rgb.r, rgb.g, rgb.b, outA);
            }

            public void Clear(Color c) { for (int i = 0; i < Pixels.Length; i++) Pixels[i] = c; }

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

            public void Dither(int x, int y, int w, int h, Color c, float density)
            {
                for (int j = y; j < y + h; j++)
                for (int i = x; i < x + w; i++)
                    if (density > Bayer(i, j)) Set(i, j, c);
            }

            static readonly int[] BayerMatrix = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

            /// <summary>4×4 Bayer 임계값 [0,1).</summary>
            public static float Bayer(int x, int y) => (BayerMatrix[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;
        }
    }
}
