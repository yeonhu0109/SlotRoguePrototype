using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SlotRogue.View
{
    /// <summary>
    /// 테이블 모듈 전용 리소스 (저해상도 픽셀 3D): 작은 PixelCanvas 텍스처, 캐시된 머티리얼, 프리미티브 헬퍼, 딜러 보조 스프라이트.
    /// 320×180에서 가는 선은 사라지므로 텍스처는 굵은 무늬 + 4×4 Bayer 디더로 그린다.
    /// </summary>
    public static class TableArt
    {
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

        static readonly Dictionary<(Color, Texture), Material> unlitCache = new Dictionary<(Color, Texture), Material>();
        static Texture2D felt, wood, leather, brick, panel, floor, beam, glow, neon;
        static Sprite dealerFallback, barrier, burn, pixel;

        // ───────────── 머티리얼 ─────────────

        /// <summary>Sprites/Default 기반 (발광/반투명). 같은 색·텍스처는 공유.</summary>
        public static Material Unlit(Color c, Texture tex = null)
        {
            var key = (c, tex);
            if (unlitCache.TryGetValue(key, out var m) && m != null) return m;
            m = Materials.Unlit(c, tex);
            unlitCache[key] = m;
            return m;
        }

        // ───────────── 표면 텍스처 (색 포함, 틴트는 흰색으로 쓴다) ─────────────

        /// <summary>펠트 16×16: 녹색 바탕 + 어두운/밝은 디더 섬유.</summary>
        public static Texture2D Felt => felt != null ? felt : felt = Paint(16, 16, "PxFelt", pc =>
        {
            pc.Clear(FeltC);
            var rng = new System.Random(3);
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                float n = (float)rng.NextDouble();
                if (n * 0.55f > PixelCanvas.Bayer(x, y) + 0.3f) pc.Set(x, y, FeltDarkC);
                else if (n > 0.93f) pc.Set(x, y, FeltLight);
            }
        });

        /// <summary>나무 판자 16×16: 가로 결, 판자 이음새 두 줄.</summary>
        public static Texture2D WoodTex => wood != null ? wood : wood = Paint(16, 16, "PxWood", pc =>
        {
            pc.Clear(Wood);
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
                if (Mathf.Sin((y * 1.7f + Mathf.Sin(x * 0.5f) * 1.2f)) > 0.6f) pc.Set(x, y, WoodHi);
            pc.HLine(0, 15, 0, WoodDark);
            pc.HLine(0, 15, 8, WoodDark);
            pc.Set(5, 4, WoodDark);
            pc.Set(12, 12, WoodDark);
        });

        /// <summary>가죽 레일 8×8: 적갈색 + 디더 주름.</summary>
        public static Texture2D Leather => leather != null ? leather : leather = Paint(8, 8, "PxLeather", pc =>
        {
            pc.Clear(new Color(0.3f, 0.1f, 0.07f));
            pc.Dither(0, 0, 8, 8, new Color(0.18f, 0.05f, 0.04f), 0.3f);
            pc.Set(2, 5, new Color(0.42f, 0.16f, 0.1f));
            pc.Set(6, 1, new Color(0.42f, 0.16f, 0.1f));
        });

        /// <summary>어두운 벽돌 32×32 (벽돌 16×8, 엇갈림). 줄눈은 2픽셀로 굵게.</summary>
        public static Texture2D Brick => brick != null ? brick : brick = Paint(32, 32, "PxBrick", pc =>
        {
            var mortar = new Color(0.06f, 0.045f, 0.045f);
            pc.Clear(mortar);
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
                        // 아래쪽 그늘 디더
                        if (y < y0 + 4 && PixelCanvas.Bayer(wx, y) < 0.4f) pc.Set(wx, y, new Color(c.r * 0.7f, c.g * 0.7f, c.b * 0.7f));
                    }
                }
            }
        });

        /// <summary>허리 판넬 16×16: 짙은 나무 틀 + 안쪽 판.</summary>
        public static Texture2D Panel => panel != null ? panel : panel = Paint(16, 16, "PxPanel", pc =>
        {
            pc.Clear(new Color(0.12f, 0.05f, 0.03f));
            pc.Rect(2, 2, 12, 12, new Color(0.2f, 0.09f, 0.05f));
            pc.HLine(2, 13, 13, new Color(0.3f, 0.15f, 0.08f));
            pc.VLine(2, 2, 13, new Color(0.26f, 0.12f, 0.06f));
            pc.Dither(3, 3, 10, 9, new Color(0.15f, 0.06f, 0.035f), 0.35f);
        });

        /// <summary>바닥 체크 16×16 (8×8 칸 2색, 디더 얼룩).</summary>
        public static Texture2D FloorTex => floor != null ? floor : floor = Paint(16, 16, "PxFloor", pc =>
        {
            var a = new Color(0.2f, 0.06f, 0.06f);
            var b = new Color(0.07f, 0.055f, 0.06f);
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
                pc.Set(x, y, ((x / 8) + (y / 8)) % 2 == 0 ? a : b);
            pc.Dither(0, 0, 16, 16, new Color(0.03f, 0.025f, 0.025f), 0.18f);
        });

        /// <summary>빛기둥 96×80: 위가 좁고 아래로 퍼지는 디더 알파 (화면 픽셀과 비슷한 밀도라 얼룩지지 않게).</summary>
        public static Texture2D Beam => beam != null ? beam : beam = Paint(96, 80, "PxBeam", pc =>
        {
            for (int y = 0; y < 80; y++)
            {
                float v = (y + 0.5f) / 80f;                 // 0 아래 → 1 위
                float half = Mathf.Lerp(48f, 10f, v);
                for (int x = 0; x < 96; x++)
                {
                    float edge = 1f - Mathf.Abs(x + 0.5f - 48f) / half;
                    float d = Mathf.Clamp01(edge * 1.6f) * Mathf.Lerp(0.3f, 1f, v);
                    if (d > PixelCanvas.Bayer(x, y)) pc.Set(x, y, Color.white);
                }
            }
        });

        /// <summary>둥근 빛 8×8 (전구·불씨 후광). 디더 원.</summary>
        public static Texture2D Glow => glow != null ? glow : glow = Paint(8, 8, "PxGlow", pc =>
        {
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
            {
                float dx = (x + 0.5f - 4f) / 4f, dy = (y + 0.5f - 4f) / 4f;
                float d = 1f - Mathf.Sqrt(dx * dx + dy * dy);
                if (d > 0.5f) pc.Set(x, y, Color.white);
                else if (d > 0f && d * 2f > PixelCanvas.Bayer(x, y)) pc.Set(x, y, A(Color.white, 0.6f));
            }
        });

        /// <summary>네온 간판 26×12: 청록 테두리 + 붉은 하트·다이아·하트.</summary>
        public static Texture2D Neon => neon != null ? neon : neon = Paint(26, 12, "PxNeon", pc =>
        {
            pc.Frame(0, 0, 26, 12, Teal);
            pc.Frame(1, 1, 24, 10, A(Teal, 0.3f));
            Heart(pc, 3, 3, NeonRed);
            for (int j = -3; j <= 3; j++) { int h = 2 - Mathf.Abs(j) * 2 / 3; pc.HLine(13 - h, 13 + h, 6 + j, NeonRed); }
            Heart(pc, 18, 3, NeonRed);
        });

        static void Heart(PixelCanvas pc, int x, int y, Color c)
        {
            string[] rows = { ".X.X.", "XXXXX", "XXXXX", ".XXX.", "..X.." };
            for (int j = 0; j < rows.Length; j++)
            for (int i = 0; i < 5; i++)
                if (rows[j][i] == 'X') pc.Set(x + i, y + rows.Length - 1 - j, c);
        }

        static Texture2D Paint(int w, int h, string name, System.Action<PixelCanvas> draw)
        {
            var pc = new PixelCanvas(w, h);
            draw(pc);
            var tex = pc.ToTexture(name);
            tex.wrapMode = TextureWrapMode.Repeat;
            return tex;
        }

        // ───────────── 메쉬 ─────────────

        /// <summary>XZ 평면의 고리/호 (펠트 장식선, 베팅 원). 각도는 +x 기준 반시계(위에서 볼 때), 도 단위.</summary>
        public static Mesh FlatArc(float r0, float r1, float a0, float a1, int segments)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float a = Mathf.Deg2Rad * Mathf.Lerp(a0, a1, (float)i / segments);
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts.Add(dir * r0);
                verts.Add(dir * r1);
                if (i == segments) continue;
                int k = i * 2;
                tris.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
            }
            var mesh = new Mesh { name = "FlatArc" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ───────────── 오브젝트 헬퍼 ─────────────

        /// <summary>프리미티브 생성. collide면 기본 콜라이더(1인칭 CharacterController 충돌용)를 남긴다.</summary>
        public static GameObject Prim(PrimitiveType type, Transform parent, string name, Vector3 localPos, Vector3 scale,
            Material mat, Vector3 euler = default, bool shadows = true, bool collide = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (!collide)
            {
                var col = go.GetComponent<Collider>();
                if (col != null) Object.Destroy(col);
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        /// <summary>보이지 않는 박스 콜라이더 (center/size는 parent 로컬).</summary>
        public static BoxCollider Blocker(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var box = go.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            return box;
        }

        /// <summary>그림자를 드리우지도 받지도 않는 Unlit 쿼드/메쉬.</summary>
        public static GameObject Glowing(Transform parent, string name, Vector3 localPos, Vector2 size, Material mat, Mesh mesh = null)
        {
            GameObject go;
            if (mesh == null) go = Prim(PrimitiveType.Quad, parent, name, localPos, new Vector3(size.x, size.y, 1f), mat, default, false);
            else
            {
                go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(parent, false);
                go.transform.localPosition = localPos;
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
            var r = go.GetComponent<Renderer>();
            r.receiveShadows = false;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        // ───────────── 딜러 보조 스프라이트 ─────────────

        /// <summary>외부 아트가 없을 때의 딜러 실루엣 (30×39, 기본 프레임과 같은 비율·눈 위치).</summary>
        public static Sprite DealerFallback
        {
            get
            {
                if (dealerFallback != null) return dealerFallback;
                var pc = new PixelCanvas(PixelArt.DealerWidth, PixelArt.DealerHeight);
                var suit = new Color(0.05f, 0.05f, 0.06f);
                var skin = new Color(0.9f, 0.68f, 0.45f);
                var shirt = new Color(0.92f, 0.9f, 0.86f);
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
                pc.HLine(12, 14, 28, new Color(1f, 0.33f, 0.33f));    // 입
                dealerFallback = pc.ToSprite("DealerFallback");
                return dealerFallback;
            }
        }

        /// <summary>방어 시 딜러 뒤에 뜨는 청록 디더 후광 (40×44).</summary>
        public static Sprite Barrier
        {
            get
            {
                if (barrier != null) return barrier;
                var pc = new PixelCanvas(40, 44);
                for (int y = 0; y < 44; y++)
                for (int x = 0; x < 40; x++)
                {
                    float dx = (x + 0.5f - 20f) / 20f, dy = (y + 0.5f - 22f) / 22f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r > 1f) continue;
                    if (r > 0.88f) pc.Set(x, y, A(Teal, 0.9f));
                    else if (r * r * 0.7f > PixelCanvas.Bayer(x, y)) pc.Set(x, y, A(Teal, 0.45f));
                }
                barrier = pc.ToSprite("DealerBarrier");
                return barrier;
            }
        }

        /// <summary>카드 태울 때 손 위 불꽃 (7×10).</summary>
        public static Sprite Burn
        {
            get
            {
                if (burn != null) return burn;
                var pc = new PixelCanvas(7, 10);
                string[] rows = { "...Y...", "..YY...", "..YOY..", ".YOOY..", ".YORYY.", "YORROY.", "YORROOY", "YORRROY", ".YORRY.", "..YYY.." };
                var map = new Dictionary<char, Color>
                {
                    { 'Y', new Color(1f, 0.85f, 0.3f) }, { 'O', new Color(1f, 0.5f, 0.1f) }, { 'R', new Color(0.9f, 0.15f, 0.05f) },
                };
                for (int j = 0; j < rows.Length; j++)
                for (int i = 0; i < 7; i++)
                    if (map.TryGetValue(rows[j][i], out var c)) pc.Set(i, rows.Length - 1 - j, c);
                burn = pc.ToSprite("DealerBurn");
                return burn;
            }
        }

        /// <summary>1×1 흰 픽셀 (눈 등 단색 점, SpriteRenderer.color로 물들인다).</summary>
        public static Sprite Pixel
        {
            get
            {
                if (pixel != null) return pixel;
                var pc = new PixelCanvas(1, 1);
                pc.Set(0, 0, Color.white);
                pixel = pc.ToSprite("TablePixel");
                return pixel;
            }
        }
    }

    /// <summary>카메라를 바라보는 쿼드 (YawOnly면 세로축만 회전 — 빛기둥용).</summary>
    public sealed class TableBillboard : MonoBehaviour
    {
        public bool YawOnly;

        void LateUpdate()
        {
            var cam = GameController.Instance != null ? GameController.Instance.Rig.Camera : Camera.main;
            if (cam == null) return;
            var d = transform.position - cam.transform.position;
            if (YawOnly) d.y = 0f;
            if (d.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(d, Vector3.up);
        }
    }
}
