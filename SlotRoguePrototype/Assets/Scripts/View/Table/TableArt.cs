using System.Collections.Generic;
using UnityEngine;

namespace SlotRogue.View
{
    /// <summary>테이블/딜러용 코드 생성 리소스: 캐시된 머티리얼·텍스처·메쉬 + 프리미티브 헬퍼.</summary>
    public static class TableArt
    {
        static readonly Dictionary<(Color, float, float, Texture), Material> litCache = new Dictionary<(Color, float, float, Texture), Material>();
        static readonly Dictionary<(Color, Texture), Material> unlitCache = new Dictionary<(Color, Texture), Material>();
        static Texture2D felt, wood, beam, leather;

        public static Material Lit(Color c, float metallic = 0f, float smoothness = 0.3f, Texture tex = null, Vector2? tiling = null)
        {
            var key = (c, metallic, smoothness, tex);
            if (tiling == null && litCache.TryGetValue(key, out var m) && m != null) return m;
            m = Materials.Lit(c, metallic, smoothness);
            if (tex != null) m.mainTexture = tex;
            if (tiling != null) { m.mainTextureScale = tiling.Value; return m; }
            litCache[key] = m;
            return m;
        }

        /// <summary>Sprites/Default 기반. 발광/반투명용. 메쉬 정점 색과 곱해진다.</summary>
        public static Material Unlit(Color c, Texture tex = null)
        {
            var key = (c, tex);
            if (unlitCache.TryGetValue(key, out var m) && m != null) return m;
            m = Materials.Unlit(c, tex);
            unlitCache[key] = m;
            return m;
        }

        /// <summary>공유 캐시를 쓰지 않는 Unlit (색/알파를 개별로 애니메이션할 때).</summary>
        public static Material UnlitInstance(Color c, Texture tex = null) => Materials.Unlit(c, tex);

        public static Texture GlowTexture => ProceduralArt.SoftGlow.texture;

        // ───────────── 텍스처 ─────────────

        /// <summary>펠트: 미세한 섬유 노이즈 (회색조 — 머티리얼 색과 곱해짐).</summary>
        public static Texture2D Felt => felt != null ? felt : felt = Raw(256, "Felt", true, (u, v, h) =>
        {
            float n = Mathf.PerlinNoise(u * 18f, v * 18f) * 0.5f + Mathf.PerlinNoise(u * 60f + 7f, v * 60f + 3f) * 0.3f + h * 0.2f;
            float g = 0.86f + n * 0.22f;
            return new Color(g, g, g, 1f);
        });

        /// <summary>나무결 (어두운 호두나무).</summary>
        public static Texture2D Wood => wood != null ? wood : wood = Raw(128, "Wood", true, (u, v, h) =>
        {
            float warp = Mathf.PerlinNoise(u * 3f, v * 0.6f) * 4f;
            float grain = Mathf.Sin((v * 40f + warp) * 1.3f) * 0.5f + 0.5f;
            float g = 0.7f + grain * 0.25f + h * 0.06f;
            return new Color(g, g * 0.92f, g * 0.85f, 1f);
        });

        /// <summary>가죽 레일: 잔주름 노이즈.</summary>
        public static Texture2D Leather => leather != null ? leather : leather = Raw(128, "Leather", true, (u, v, h) =>
        {
            float n = Mathf.PerlinNoise(u * 24f, v * 24f);
            float g = 0.8f + n * 0.25f + h * 0.05f;
            return new Color(g, g, g, 1f);
        });

        /// <summary>빛기둥: 위가 좁고 밝으며 아래로 퍼지고 흐려지는 사다리꼴. 가장자리 부드럽게.</summary>
        public static Texture2D Beam => beam != null ? beam : beam = RawRect(64, 128, "Beam", (u, v) =>
        {
            float half = Mathf.Lerp(0.5f, 0.1f, v);              // v=0 아래(넓음), v=1 위(좁음)
            float dx = Mathf.Abs(u - 0.5f) / half;
            float edge = Mathf.Clamp01(1f - dx);
            edge = edge * edge * (3f - 2f * edge);
            float vert = Mathf.Lerp(0.25f, 1f, v * v) * Mathf.Clamp01(v / 0.12f);
            return new Color(1f, 1f, 1f, edge * vert);
        });

        static Texture2D Raw(int n, string name, bool repeat, System.Func<float, float, float, Color> f)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true)
            {
                name = name,
                wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4,
            };
            var px = new Color[n * n];
            var rng = new System.Random(n * 31 + name.Length);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                px[y * n + x] = f((float)x / n, (float)y / n, (float)rng.NextDouble());
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        static Texture2D RawRect(int w, int h, string name, System.Func<float, float, Color> f)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = f((x + 0.5f) / w, (y + 0.5f) / h);
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        // ───────────── 메쉬 ─────────────

        /// <summary>XZ 평면의 고리/호 (테이블 펠트 장식선, 베팅 원). 각도는 +x 기준 반시계(위에서 볼 때), 도 단위.</summary>
        public static Mesh FlatArc(float r0, float r1, float a0, float a1, int segments)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var uvs = new List<Vector2>();
            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                float a = Mathf.Deg2Rad * Mathf.Lerp(a0, a1, t);
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts.Add(dir * r0);
                verts.Add(dir * r1);
                uvs.Add(new Vector2(t, 0f));
                uvs.Add(new Vector2(t, 1f));
                if (i == segments) continue;
                int k = i * 2;
                tris.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
            }
            var mesh = new Mesh { name = "FlatArc" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>세로 원통 껍질 일부 (방어막). 아래→위로 정점 색이 bottom→top.</summary>
        public static Mesh ShellArc(float radius, float height, float a0, float a1, int segments, Color bottom, Color top)
        {
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                float a = Mathf.Deg2Rad * Mathf.Lerp(a0, a1, t);
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                float edge = Mathf.Sin(t * Mathf.PI); // 양 끝은 흐리게
                verts.Add(dir);
                verts.Add(dir + Vector3.up * height);
                colors.Add(new Color(bottom.r, bottom.g, bottom.b, bottom.a * edge));
                colors.Add(new Color(top.r, top.g, top.b, top.a * edge));
                uvs.Add(new Vector2(t, 0f));
                uvs.Add(new Vector2(t, 1f));
                if (i == segments) continue;
                int k = i * 2;
                tris.AddRange(new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2 });
            }
            var mesh = new Mesh { name = "ShellArc" };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ───────────── 오브젝트 헬퍼 ─────────────

        public static GameObject Prim(PrimitiveType type, Transform parent, string name, Vector3 localPos, Vector3 scale,
            Material mat, Vector3 euler = default, bool shadows = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>그림자를 드리우지도 받지도 않는 Unlit 쿼드/메쉬.</summary>
        public static GameObject Glow(Transform parent, string name, Vector3 localPos, Vector2 size, Material mat, Mesh mesh = null)
        {
            var go = mesh == null ? Prim(PrimitiveType.Quad, parent, name, localPos, new Vector3(size.x, size.y, 1f), mat, default, false)
                : MeshObject(parent, name, mesh, mat, localPos);
            var r = go.GetComponent<Renderer>();
            r.receiveShadows = false;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        public static GameObject MeshObject(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        /// <summary>a→b를 잇는 원기둥(팔 등). 원기둥 프리미티브는 높이 2, 지름 1.</summary>
        public static void Stretch(Transform cylinder, Vector3 a, Vector3 b, float thickness)
        {
            var d = b - a;
            cylinder.position = (a + b) * 0.5f;
            cylinder.rotation = d.sqrMagnitude > 1e-6f ? Quaternion.FromToRotation(Vector3.up, d) : Quaternion.identity;
            var parentScale = cylinder.parent != null ? cylinder.parent.lossyScale : Vector3.one;
            cylinder.localScale = new Vector3(thickness / parentScale.x, d.magnitude * 0.5f / parentScale.y, thickness / parentScale.z);
        }
    }

    /// <summary>카메라를 바라보는 쿼드 (yawOnly면 세로축만 회전 — 빛기둥용).</summary>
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
