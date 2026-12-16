using System.Collections;
using System.Collections.Generic;
using SlotRogue.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace SlotRogue.View
{
    /// <summary>
    /// 방·테이블·조명·칩·딜러 (저해상도 픽셀 3D, Rig.TableRoot 아래). 딜러만 2D 빌보드(<see cref="TableDealer"/>).
    /// 지하 카지노: 머리 위 따뜻한 스포트라이트 하나(그림자) + 차갑고 어두운 앰비언트/림, 벽등 두 개.
    /// 방은 걸어 다닐 수 있다: 바닥·벽·테이블·기둥에 BoxCollider (1인칭 CharacterController용). 범위 <see cref="RoomMin"/>~<see cref="RoomMax"/>.
    /// z &lt; -4.5(플레이어 뒤)는 상점 자리라 비워 두고 조명만 켠다.
    /// 테이블 왼쪽 SlotAnchor 주변(월드 x -2.3~-0.4, z -0.4~0.9, 높이 1.5)은 슬롯 머신 자리라 비워 둔다.
    /// 칩: 플레이어 칩 더미 = 플레이어 칩 수, 판돈 = 적 힘, 딜러 칩 더미 = 판돈으로 밀어 보낼 재고.
    /// </summary>
    public sealed class TableView : GameModule
    {
        /// <summary>바닥 높이 (테이블 면 y=0 기준).</summary>
        public const float FloorY = -0.92f;
        /// <summary>걸어 다닐 수 있는 방 안쪽 경계 (월드 좌표, 벽 안쪽 면). y는 바닥~천장.</summary>
        public static readonly Vector3 RoomMin = new Vector3(-6f, FloorY, -9f);
        public static readonly Vector3 RoomMax = new Vector3(6f, 4.2f, 5f);

        static readonly Vector3 PlayerRing = new Vector3(0f, 0f, -0.6f);
        static readonly Vector3 PotRing = new Vector3(1.7f, 0f, 0.7f);
        static readonly Vector3 DealerStacks = new Vector3(2.2f, 0f, 1.75f);
        const float ChipHeight = 0.03f, ChipSize = 0.15f;
        const int DealerChipCount = 24, MaxPlayerChips = 40, MaxPot = 30;

        TableDealer dealer;
        Transform props, potRoot, playerChipRoot, dealerChipRoot;
        Light spot;
        Vector3 propsBase;
        float jolt;
        readonly List<GameObject> playerChips = new List<GameObject>();
        readonly List<Transform> potChips = new List<Transform>();
        readonly List<Transform> dealerChips = new List<Transform>();
        Material chipRed, chipBlack, chipGold, chipSteel, chipIvory;

        /// <summary>0이면 딜러가 없음(등장 전/쓰러짐). HUD 의도 아이콘 표시용.</summary>
        public float DealerPresence => dealer != null && dealer.gameObject.activeInHierarchy ? dealer.Presence : 0f;

        // ───────────── 생성 ─────────────

        protected override void Build()
        {
            // 칩은 작아서 텍스처 대신 진한 단색 (320×180에서 색 덩어리로 읽히게)
            chipRed = Materials.Lit(new Color(0.75f, 0.08f, 0.08f), 0f, 0.4f);
            chipBlack = Materials.Lit(new Color(0.08f, 0.08f, 0.1f), 0f, 0.5f);
            chipGold = Materials.Lit(new Color(0.95f, 0.7f, 0.25f), 0.5f, 0.5f);
            chipSteel = Materials.Lit(new Color(0.3f, 0.45f, 0.75f), 0.2f, 0.5f);
            chipIvory = Materials.Lit(new Color(0.85f, 0.82f, 0.74f), 0f, 0.4f);

            BuildLighting();
            BuildRoom();
            BuildTable();
            BuildProps();
        }

        void BuildLighting()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.075f, 0.085f, 0.12f);   // 어둡고 차가운 앰비언트
            RenderSettings.skybox = null;
            RenderSettings.fog = false;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = ReflectionCube();
            RenderSettings.reflectionIntensity = 1f;
            QualitySettings.shadowDistance = 16f;
            QualitySettings.pixelLightCount = Mathf.Max(QualitySettings.pixelLightCount, 6);

            // 머리 위 단일 스포트라이트 (테이블+딜러, 유일한 그림자 광원)
            spot = AddLight("OverheadSpot", LightType.Spot, new Vector3(0f, 3.7f, 0.7f), new Color(1f, 0.85f, 0.62f), 4f, 10f);
            spot.transform.LookAt(new Vector3(0f, 0f, 1.0f));
            spot.spotAngle = 80f;
            spot.shadows = LightShadows.Hard;   // 저해상도라 단단한 그림자가 더 잘 읽힌다
            spot.shadowStrength = 0.85f;
            spot.shadowNormalBias = 0.3f;

            // 차가운 림 라이트 (딜러 등 뒤에서) — 방 전체 윤곽이 희미하게 보이도록
            var rim = AddLight("RimLight", LightType.Directional, Vector3.zero, new Color(0.45f, 0.58f, 0.95f), 0.3f, 0f);
            rim.transform.rotation = Quaternion.Euler(25f, 160f, 0f);

            // 양쪽 벽등 (어둠 속 따뜻한 점)
            foreach (float x in new[] { -5.5f, 5.5f })
                AddLight("Sconce", LightType.Point, new Vector3(x, 2.2f, 0.5f), new Color(1f, 0.6f, 0.32f), 1.6f, 5f);

            // 상점 자리 (플레이어 뒤) 천장등
            AddLight("ShopLight", LightType.Point, new Vector3(0f, 3.4f, -6.8f), new Color(1f, 0.78f, 0.5f), 1.8f, 7f);
        }

        Light AddLight(string name, LightType type, Vector3 pos, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Rig.TableRoot, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = type;
            l.color = color;
            l.intensity = intensity;
            if (range > 0f) l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        /// <summary>금속(놋쇠/칩) 반사용 작은 큐브맵: 위쪽만 따뜻하게 밝고 나머지는 어둠.</summary>
        static Cubemap ReflectionCube()
        {
            const int n = 8;
            var cube = new Cubemap(n, TextureFormat.RGBA32, false) { name = "TableReflection" };
            var faces = new[] { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ };
            foreach (var f in faces)
            {
                var px = new Color[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    Color c;
                    if (f == CubemapFace.PositiveY)
                    {
                        float r = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 0.8f);
                        c = new Color(0.9f, 0.72f, 0.5f) * (0.15f + r * r * 1.2f);
                    }
                    else if (f == CubemapFace.NegativeY) c = new Color(0.01f, 0.02f, 0.015f);
                    else
                    {
                        float up = Mathf.Clamp01(-dy);
                        c = new Color(0.03f, 0.035f, 0.05f) + new Color(0.25f, 0.18f, 0.12f) * (up * up * up);
                    }
                    px[y * n + x] = c;
                }
                cube.SetPixels(px, f);
            }
            cube.Apply();
            return cube;
        }

        void BuildRoom()
        {
            var room = new GameObject("Room").transform;
            room.SetParent(Rig.TableRoot, false);

            var min = RoomMin;
            var max = RoomMax;
            float w = max.x - min.x, d = max.z - min.z, h = max.y - min.y;
            float cx = (min.x + max.x) * 0.5f, cz = (min.z + max.z) * 0.5f, cy = (min.y + max.y) * 0.5f;
            const float t = 0.4f;   // 벽 두께 (방 밖으로)

            // 바닥: 체크 타일 (텍스처 1장 = 1m, 칸 0.5m). 윗면 = FloorY.
            var floor = TableArt.Prim(PrimitiveType.Cube, room, "Floor", new Vector3(cx, min.y - 0.1f, cz), new Vector3(w + t * 2f, 0.2f, d + t * 2f),
                Materials.PixelLit(TableArt.FloorTex, Color.white, new Vector2(w + t * 2f, d + t * 2f)), default, false, true);
            floor.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            TableArt.Prim(PrimitiveType.Cube, room, "Ceiling", new Vector3(cx, max.y + 0.1f, cz), new Vector3(w + t * 2f, 0.2f, d + t * 2f),
                Materials.Lit(new Color(0.03f, 0.025f, 0.025f), 0f, 0f), default, false, true);

            // 벽: 어두운 벽돌 (텍스처 1장 = 2m) + 허리 높이 나무 판넬
            Wall(room, "WallBack", new Vector3(cx, cy, max.z + t * 0.5f), new Vector3(w + t * 2f, h, t), w + t * 2f, h);
            Wall(room, "WallFront", new Vector3(cx, cy, min.z - t * 0.5f), new Vector3(w + t * 2f, h, t), w + t * 2f, h);
            Wall(room, "WallLeft", new Vector3(min.x - t * 0.5f, cy, cz), new Vector3(t, h, d), d, h);
            Wall(room, "WallRight", new Vector3(max.x + t * 0.5f, cy, cz), new Vector3(t, h, d), d, h);
            const float wh = 1.1f, wt = 0.08f;
            var panel = Materials.PixelLit(TableArt.Panel, Color.white, new Vector2(w / 0.8f, wh / 0.8f));
            var panelSide = Materials.PixelLit(TableArt.Panel, Color.white, new Vector2(d / 0.8f, wh / 0.8f));
            float py = min.y + wh * 0.5f;
            TableArt.Prim(PrimitiveType.Cube, room, "WainscotBack", new Vector3(cx, py, max.z - wt * 0.5f), new Vector3(w, wh, wt), panel);
            TableArt.Prim(PrimitiveType.Cube, room, "WainscotFront", new Vector3(cx, py, min.z + wt * 0.5f), new Vector3(w, wh, wt), panel);
            TableArt.Prim(PrimitiveType.Cube, room, "WainscotLeft", new Vector3(min.x + wt * 0.5f, py, cz), new Vector3(wt, wh, d), panelSide);
            TableArt.Prim(PrimitiveType.Cube, room, "WainscotRight", new Vector3(max.x - wt * 0.5f, py, cz), new Vector3(wt, wh, d), panelSide);

            // 딜러 양옆 뒤 기둥 (굵게, 충돌 있음)
            var pillar = Materials.PixelLit(TableArt.Brick, new Color(0.75f, 0.7f, 0.7f), new Vector2(0.5f, h / 2f));
            foreach (float x in new[] { -4.4f, 4.4f })
                TableArt.Prim(PrimitiveType.Cube, room, "Pillar", new Vector3(x, cy, 3.9f), new Vector3(0.8f, h, 0.8f), pillar, default, true, true);

            // 벽등: 갓 + 전구 + 후광
            var shade = Materials.Lit(new Color(0.35f, 0.25f, 0.12f), 0.6f, 0.5f);
            foreach (float x in new[] { min.x + 0.12f, max.x - 0.12f })
            {
                var pos = new Vector3(x, 2.2f, 0.5f);
                TableArt.Prim(PrimitiveType.Cube, room, "SconceBase", pos, new Vector3(0.24f, 0.36f, 0.24f), shade, default, false);
                Billboard(TableArt.Glowing(room, "SconceBulb", pos + Vector3.up * 0.25f, new Vector2(0.2f, 0.2f), TableArt.Unlit(new Color(1f, 0.82f, 0.5f), TableArt.Glow)));
                Billboard(TableArt.Glowing(room, "SconceHalo", pos + Vector3.up * 0.25f, new Vector2(0.9f, 0.9f), TableArt.Unlit(new Color(1f, 0.6f, 0.3f, 0.22f), TableArt.Glow)));
            }

            // 뒷벽 네온 간판 (딜러 오른쪽 뒤)
            TableArt.Glowing(room, "NeonSign", new Vector3(2.6f, 2.5f, max.z - 0.02f), new Vector2(2.6f, 1.2f), TableArt.Unlit(Color.white, TableArt.Neon));
            TableArt.Glowing(room, "NeonSpill", new Vector3(2.6f, 2.5f, max.z - 0.03f), new Vector2(3.4f, 2.0f), TableArt.Unlit(new Color(0.2f, 0.85f, 0.8f, 0.08f), TableArt.Glow));

            // 머리 위 전등: 갓 + 빛기둥 (디더 반투명 쿼드 두 겹) + 먼지
            TableArt.Prim(PrimitiveType.Cylinder, room, "LampShade", new Vector3(0f, 3.75f, 0.7f), new Vector3(0.9f, 0.12f, 0.9f), Materials.Lit(new Color(0.1f, 0.08f, 0.06f)), default, false);
            TableArt.Prim(PrimitiveType.Cylinder, room, "LampCord", new Vector3(0f, 4.0f, 0.7f), new Vector3(0.05f, 0.2f, 0.05f), Materials.Lit(new Color(0.05f, 0.05f, 0.05f)), default, false);
            var beamColor = new Color(1f, 0.86f, 0.62f);
            var outer = TableArt.Glowing(room, "Beam", new Vector3(0f, 1.85f, 1.0f), new Vector2(4.6f, 3.7f), TableArt.Unlit(new Color(beamColor.r, beamColor.g, beamColor.b, 0.06f), TableArt.Beam));
            outer.AddComponent<TableBillboard>().YawOnly = true;
            var core = TableArt.Glowing(room, "BeamCore", new Vector3(0f, 1.85f, 1.05f), new Vector2(2.4f, 3.7f), TableArt.Unlit(new Color(beamColor.r, beamColor.g, beamColor.b, 0.05f), TableArt.Beam));
            core.AddComponent<TableBillboard>().YawOnly = true;
            Dust(room);

            // 상점 자리 천장등 갓 (빛은 BuildLighting의 ShopLight)
            TableArt.Prim(PrimitiveType.Cylinder, room, "ShopLampShade", new Vector3(0f, 3.6f, -6.8f), new Vector3(0.6f, 0.1f, 0.6f), Materials.Lit(new Color(0.1f, 0.08f, 0.06f)), default, false);
            Billboard(TableArt.Glowing(room, "ShopBulb", new Vector3(0f, 3.48f, -6.8f), new Vector2(0.25f, 0.25f), TableArt.Unlit(new Color(1f, 0.85f, 0.55f), TableArt.Glow)));
        }

        static void Wall(Transform room, string name, Vector3 center, Vector3 size, float length, float height)
        {
            var mat = Materials.PixelLit(TableArt.Brick, Color.white, new Vector2(length / 2f, height / 2f));
            var go = TableArt.Prim(PrimitiveType.Cube, room, name, center, size, mat, default, false, true);
            go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static void Billboard(GameObject go) => go.AddComponent<TableBillboard>();

        static void Dust(Transform parent)
        {
            var go = new GameObject("Dust");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 1.9f, 1.0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 8f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.05f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.05f);   // 저해상도에서 1픽셀 정도
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.9f, 0.75f, 0.45f), new Color(1f, 0.95f, 0.85f, 0.2f));
            main.maxParticles = 80;
            var emission = ps.emission;
            emission.rateOverTime = 8f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(3.2f, 3.2f, 2.2f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.05f;
            noise.frequency = 0.3f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = TableArt.Unlit(Color.white, TableArt.Glow);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
        }

        void BuildTable()
        {
            var table = new GameObject("Table").transform;
            table.SetParent(Rig.TableRoot, false);

            const float x0 = -3.1f, x1 = 3.1f, z0 = -1.6f, z1 = 2.05f;
            float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f, w = x1 - x0, d = z1 - z0;
            // 펠트 (텍스처 1장 = 0.5m)
            var felt = Materials.PixelLit(TableArt.Felt, Color.white, new Vector2(w * 2f, d * 2f), 0.05f);
            TableArt.Prim(PrimitiveType.Cube, table, "Felt", new Vector3(cx, -0.06f, cz), new Vector3(w, 0.12f, d), felt);

            // 테이블 몸통 (펠트 아래 나무 에이프런) + 받침
            var wood = Materials.PixelLit(TableArt.WoodTex, Color.white, new Vector2(w, 0.5f), 0.3f);
            TableArt.Prim(PrimitiveType.Cube, table, "Apron", new Vector3(cx, -0.3f, cz), new Vector3(w + 0.5f, 0.36f, d + 0.5f), wood);
            TableArt.Prim(PrimitiveType.Cube, table, "Base", new Vector3(cx, -0.7f, cz), new Vector3(w - 1.2f, 0.5f, d - 1.0f), Materials.Lit(new Color(0.08f, 0.045f, 0.03f)));

            // 패드 레일 (가죽) + 놋쇠 띠 — 굵게
            var leather = Materials.PixelLit(TableArt.Leather, Color.white, new Vector2(w * 2f, 1f), 0.35f);
            var brass = Materials.Lit(Theme.Brass, 0.85f, 0.65f);
            const float rw = 0.3f, rh = 0.12f;
            Rail(table, leather, brass, new Vector3(cx, rh * 0.5f, z0 - rw * 0.5f), new Vector3(w + rw * 2f, rh, rw), Vector3.forward);
            Rail(table, leather, brass, new Vector3(cx, rh * 0.5f, z1 + rw * 0.5f), new Vector3(w + rw * 2f, rh, rw), Vector3.back);
            Rail(table, leather, brass, new Vector3(x0 - rw * 0.5f, rh * 0.5f, cz), new Vector3(rw, rh, d), Vector3.right);
            Rail(table, leather, brass, new Vector3(x1 + rw * 0.5f, rh * 0.5f, cz), new Vector3(rw, rh, d), Vector3.left);

            // 충돌: 테이블 전체를 덮는 박스 (바닥~레일 위)
            TableArt.Blocker(table, "TableCollider", new Vector3(cx, (FloorY + rh) * 0.5f, cz), new Vector3(w + rw * 2f + 0.1f, rh - FloorY, d + rw * 2f + 0.1f));

            // 펠트 위 장식선 (Unlit 놋쇠빛, 저해상도에서 보이도록 굵게)
            var line = TableArt.Unlit(new Color(0.95f, 0.75f, 0.38f, 0.55f));
            var faint = TableArt.Unlit(new Color(0.95f, 0.75f, 0.38f, 0.3f));
            var deco = new Vector3(0f, 0.004f, 2.35f);
            TableArt.Glowing(table, "ArcInner", deco, Vector2.one, line, TableArt.FlatArc(2.15f, 2.22f, 192f, 348f, 48));
            TableArt.Glowing(table, "ArcOuter", deco, Vector2.one, faint, TableArt.FlatArc(2.48f, 2.53f, 194f, 346f, 48));
            foreach (var ring in new[] { PlayerRing, PotRing })
                TableArt.Glowing(table, "BetRing", ring + Vector3.up * 0.004f, Vector2.one, line, TableArt.FlatArc(0.34f, 0.39f, 0f, 360f, 32));
        }

        static void Rail(Transform parent, Material leather, Material brass, Vector3 center, Vector3 size, Vector3 inward)
        {
            TableArt.Prim(PrimitiveType.Cube, parent, "Rail", center, size, leather);
            // 펠트 쪽 가장자리의 놋쇠 띠
            var stripSize = inward.x != 0f ? new Vector3(0.05f, size.y * 0.6f, size.z) : new Vector3(size.x, size.y * 0.6f, 0.05f);
            var offset = new Vector3(inward.x * (size.x * 0.5f), -size.y * 0.15f, inward.z * (size.z * 0.5f));
            TableArt.Prim(PrimitiveType.Cube, parent, "Brass", center + offset, stripSize, brass);
        }

        void BuildProps()
        {
            props = new GameObject("Props").transform;
            props.SetParent(Rig.TableRoot, false);
            propsBase = props.localPosition;

            // 재떨이 + 불씨 + 연기 (딜러 왼쪽 앞)
            var ashtray = new GameObject("Ashtray").transform;
            ashtray.SetParent(props, false);
            ashtray.localPosition = new Vector3(-2.5f, 0f, 1.55f);
            TableArt.Prim(PrimitiveType.Cylinder, ashtray, "Bowl", new Vector3(0f, 0.03f, 0f), new Vector3(0.36f, 0.03f, 0.36f), Materials.Lit(new Color(0.2f, 0.22f, 0.24f), 0.2f, 0.8f));
            TableArt.Prim(PrimitiveType.Cylinder, ashtray, "Ash", new Vector3(0f, 0.062f, 0f), new Vector3(0.26f, 0.004f, 0.26f), Materials.Lit(new Color(0.22f, 0.2f, 0.19f)));
            TableArt.Prim(PrimitiveType.Cylinder, ashtray, "Butt", new Vector3(0.06f, 0.08f, -0.02f), new Vector3(0.035f, 0.08f, 0.035f), Materials.Lit(new Color(0.9f, 0.85f, 0.78f)), new Vector3(0f, 0f, 80f));
            var emberPos = new Vector3(-0.03f, 0.08f, -0.02f);
            Billboard(TableArt.Glowing(ashtray, "Ember", emberPos, new Vector2(0.1f, 0.1f), TableArt.Unlit(new Color(1f, 0.45f, 0.1f), TableArt.Glow)));
            Billboard(TableArt.Glowing(ashtray, "EmberGlow", emberPos, new Vector2(0.25f, 0.25f), TableArt.Unlit(new Color(1f, 0.4f, 0.1f, 0.4f), TableArt.Glow)));
            Smoke(ashtray, emberPos);

            // 리볼버 (러시안 룰렛) — 플레이어 오른쪽 앞, 굵게
            var gun = new GameObject("Revolver").transform;
            gun.SetParent(props, false);
            gun.localPosition = new Vector3(1.5f, 0.05f, -0.9f);
            gun.localEulerAngles = new Vector3(0f, -145f, 0f);
            var steel = Materials.Lit(new Color(0.3f, 0.3f, 0.33f), 0.8f, 0.6f);
            TableArt.Prim(PrimitiveType.Cylinder, gun, "Barrel", new Vector3(0.26f, 0.03f, 0f), new Vector3(0.06f, 0.18f, 0.06f), steel, new Vector3(0f, 0f, 90f));
            TableArt.Prim(PrimitiveType.Cylinder, gun, "Drum", new Vector3(0.0f, 0.025f, 0f), new Vector3(0.15f, 0.06f, 0.15f), steel, new Vector3(0f, 0f, 90f));
            TableArt.Prim(PrimitiveType.Cube, gun, "Frame", new Vector3(-0.1f, 0.015f, 0f), new Vector3(0.14f, 0.08f, 0.06f), steel);
            TableArt.Prim(PrimitiveType.Cube, gun, "Grip", new Vector3(-0.22f, 0f, 0f), new Vector3(0.2f, 0.06f, 0.07f), Materials.PixelLit(TableArt.WoodTex, Color.white));
            for (int i = 0; i < 2; i++)
                TableArt.Prim(PrimitiveType.Capsule, props, "Bullet", new Vector3(1.1f + i * 0.1f, 0.02f, -1.1f - i * 0.04f), new Vector3(0.04f, 0.05f, 0.04f), chipGold, new Vector3(90f, 20f * i, 0f));

            // 카드 더미 (딜러 오른쪽)
            var deck = new GameObject("Deck").transform;
            deck.SetParent(props, false);
            deck.localPosition = new Vector3(2.6f, 0f, 1.0f);
            deck.localEulerAngles = new Vector3(0f, -12f, 0f);
            var cardBack = Materials.Lit(new Color(0.55f, 0.06f, 0.08f), 0f, 0.4f);
            var cardEdge = Materials.Lit(new Color(0.85f, 0.83f, 0.76f), 0f, 0.3f);
            TableArt.Prim(PrimitiveType.Cube, deck, "Stack", new Vector3(0f, 0.04f, 0f), new Vector3(0.2f, 0.08f, 0.28f), cardEdge);
            TableArt.Prim(PrimitiveType.Cube, deck, "Top", new Vector3(0f, 0.081f, 0f), new Vector3(0.2f, 0.003f, 0.28f), cardBack);
            for (int i = 0; i < 3; i++)
            {
                var c = TableArt.Prim(PrimitiveType.Cube, deck, "Spread", new Vector3(-0.32f - i * 0.08f, 0.003f + i * 0.002f, 0.1f + i * 0.05f),
                    new Vector3(0.2f, 0.003f, 0.28f), cardBack, new Vector3(0f, 25f + i * 12f, 0f));
                c.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            // 장식용 칩 더미 (테이블 오른쪽 가장자리 — 왼쪽은 슬롯 머신 자리)
            Stack(props, new Vector3(2.75f, 0f, 0.2f), 7, chipBlack, chipIvory);
            Stack(props, new Vector3(2.6f, 0f, 0.38f), 4, chipRed, chipIvory);
            Stack(props, new Vector3(2.8f, 0f, -0.5f), 5, chipSteel, chipIvory);

            dealerChipRoot = new GameObject("DealerChips").transform;
            dealerChipRoot.SetParent(props, false);
            potRoot = new GameObject("Pot").transform;
            potRoot.SetParent(props, false);
            playerChipRoot = new GameObject("PlayerChips").transform;
            playerChipRoot.SetParent(props, false);
        }

        void Stack(Transform parent, Vector3 pos, int count, Material a, Material b)
        {
            for (int i = 0; i < count; i++)
                Chip(parent, pos + new Vector3(Random.Range(-0.006f, 0.006f), ChipHeight * (i + 0.5f), Random.Range(-0.006f, 0.006f)), i % 3 == 2 ? b : a);
        }

        GameObject Chip(Transform parent, Vector3 localPos, Material mat)
        {
            var go = TableArt.Prim(PrimitiveType.Cylinder, parent, "Chip", localPos, new Vector3(ChipSize, ChipHeight * 0.5f, ChipSize), mat);
            go.transform.localEulerAngles = new Vector3(0f, Random.Range(0f, 360f), 0f);
            return go;
        }

        static void Smoke(Transform parent, Vector3 pos)
        {
            var go = new GameObject("Smoke");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos + Vector3.up * 0.02f;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 4.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.14f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.16f);
            main.startColor = new Color(0.75f, 0.75f, 0.8f, 0.14f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 40;
            var emission = ps.emission;
            emission.rateOverTime = 6f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 6f;
            shape.radius = 0.01f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 3f));
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.12f;
            noise.frequency = 0.6f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = TableArt.Unlit(Color.white, TableArt.Glow);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
        }

        // ───────────── 칩 더미 상태 ─────────────

        static Vector3 StackOffset(int stack)
        {
            switch (stack % 6)
            {
                case 0: return new Vector3(0f, 0f, 0f);
                case 1: return new Vector3(0.17f, 0f, 0.05f);
                case 2: return new Vector3(-0.16f, 0f, 0.07f);
                case 3: return new Vector3(0.03f, 0f, -0.16f);
                case 4: return new Vector3(-0.1f, 0f, -0.13f);
                default: return new Vector3(0.15f, 0f, -0.11f);
            }
        }

        Vector3 PotSlot(int i) => PotRing + StackOffset(i / 6) + Vector3.up * (ChipHeight * (i % 6 + 0.5f));

        void ResetDealerChips()
        {
            foreach (var c in dealerChips) if (c != null) Destroy(c.gameObject);
            dealerChips.Clear();
            foreach (var c in potChips) if (c != null) Destroy(c.gameObject);
            potChips.Clear();
            for (int i = 0; i < DealerChipCount; i++)
            {
                int stack = i / 8, level = i % 8;
                var pos = DealerStacks + new Vector3(stack * 0.17f - 0.17f, ChipHeight * (level + 0.5f), stack % 2 * 0.08f);
                dealerChips.Add(Chip(dealerChipRoot, pos, stack == 1 ? chipBlack : chipRed).transform);
            }
        }

        void SyncPlayerChips(int chips)
        {
            int n = Mathf.Clamp(chips, 0, MaxPlayerChips);
            while (playerChips.Count < n)
            {
                int i = playerChips.Count;
                var pos = PlayerRing + StackOffset(i / 8) + Vector3.up * (ChipHeight * (i % 8 + 0.5f));
                playerChips.Add(Chip(playerChipRoot, pos, (i / 8) % 2 == 0 ? chipGold : chipSteel));
            }
            for (int i = 0; i < playerChips.Count; i++) playerChips[i].SetActive(i < n);
        }

        void SyncPot(int strength)
        {
            int n = Mathf.Clamp(strength, 0, MaxPot);
            while (potChips.Count > n) { Destroy(potChips[potChips.Count - 1].gameObject); potChips.RemoveAt(potChips.Count - 1); }
            while (potChips.Count < n)
            {
                int i = potChips.Count;
                potChips.Add(Chip(potRoot, PotSlot(i), i % 2 == 0 ? chipRed : chipBlack).transform);
            }
        }

        // ───────────── 이벤트 ─────────────

        protected override void OnBattleStarted(Battle battle)
        {
            if (dealer != null) Destroy(dealer.gameObject);
            int floor = Game.Run.Floor;
            dealer = TableDealer.Create(Rig, floor);
            // 층별 스포트 색: 0 따뜻한 술집, 1 차가운 카운터, 2 심연(어두운 핏빛)
            spot.color = floor <= 0 ? new Color(1f, 0.82f, 0.6f) : floor == 1 ? new Color(0.85f, 0.9f, 1f) : new Color(0.9f, 0.45f, 0.4f);
            spot.intensity = floor >= 2 ? 3f : 4f;
            ResetDealerChips();
            SyncPot(battle.Enemy.Strength);
            SyncPlayerChips(battle.Player.Chips);
            jolt = 0f;
            Sequencer.Enqueue(dealer.Enter());
        }

        protected override void OnBattleEvent(BattleEvent e)
        {
            var d = dealer;
            if (d == null) return;
            switch (e.Type)
            {
                case BattleEventType.EnemyActing:
                {
                    var intent = Battle.Enemy.CurrentIntent; // Advance 전이라 지금 행동하는 의도
                    if (e.Amount > 0) Sequencer.Enqueue(d.Attack(() => jolt = 1f));
                    else Sequencer.Enqueue(d.Gesture(intent.Block > 0, intent.Strength > 0));
                    break;
                }
                case BattleEventType.EnemyDamaged:
                {
                    int amount = e.Amount, absorbed = e.Absorbed;
                    Sequencer.Enqueue(() => d.Flinch(amount, absorbed));
                    break;
                }
                case BattleEventType.EnemyBlockChanged:
                    if (e.Value > 0) Sequencer.Enqueue(d.RaiseBlock());
                    else Sequencer.Enqueue(() => d.SetBlockLevel(0f));
                    break;
                case BattleEventType.EnemyStrengthGained:
                    Sequencer.Enqueue(PushChips(d, e.Amount));
                    break;
                case BattleEventType.CardBurned:
                    Sequencer.Enqueue(d.BurnCard());
                    break;
                case BattleEventType.AttackNegated:
                case BattleEventType.Jackpot:
                    Sequencer.Enqueue(d.Startle);
                    break;
                case BattleEventType.GambleFailed:
                    Sequencer.Enqueue(d.Chuckle);
                    break;
                case BattleEventType.ChipsChanged:
                {
                    int chips = e.Value;
                    Sequencer.Enqueue(() => SyncPlayerChips(chips));
                    break;
                }
                case BattleEventType.BattleWon:
                    Sequencer.Enqueue(d.Collapse());
                    break;
                case BattleEventType.BattleLost:
                    Sequencer.Enqueue(d.Laugh(0.6f));
                    break;
            }
        }

        protected override void OnStateChanged()
        {
            // 연출이 끝난 뒤 최종 동기화 (어긋남 방지)
            Sequencer.Enqueue(() =>
            {
                var b = Battle;
                if (b == null) return;
                SyncPlayerChips(b.Player.Chips);
                if (potChips.Count != Mathf.Clamp(b.Enemy.Strength, 0, MaxPot)) SyncPot(b.Enemy.Strength);
            });
        }

        /// <summary>판돈 올리기: 딜러가 몸을 숙이고, 딜러 칩 더미에서 칩이 판돈 원으로 미끄러져 간다.</summary>
        IEnumerator PushChips(TableDealer d, int amount)
        {
            int count = Mathf.Clamp(Mathf.Min(amount, MaxPot - potChips.Count), 0, MaxPot);
            var moving = new List<Transform>();
            var from = new List<Vector3>();
            var to = new List<Vector3>();
            for (int i = 0; i < count; i++)
            {
                Transform chip;
                if (dealerChips.Count > 0)
                {
                    chip = dealerChips[dealerChips.Count - 1];
                    dealerChips.RemoveAt(dealerChips.Count - 1);
                }
                else chip = Chip(dealerChipRoot, DealerStacks + Vector3.up * ChipHeight * 0.5f, chipRed).transform;
                chip.SetParent(potRoot, true);
                moving.Add(chip);
                from.Add(chip.localPosition);
                to.Add(PotSlot(potChips.Count + i));
            }

            d.LeanIn();
            yield return new WaitForSeconds(0.12f);
            // 위로 살짝 뜨며 한 장씩 시차를 두고 미끄러져 간다
            yield return Tween.Run(0.38f, k =>
            {
                for (int i = 0; i < moving.Count; i++)
                {
                    float ki = Mathf.Clamp01(k * 1.25f - i * 0.25f / Mathf.Max(1, moving.Count));
                    var p = Vector3.Lerp(from[i], to[i], Ease.InOutQuad(ki));
                    p.y += Mathf.Sin(ki * Mathf.PI) * 0.1f;
                    moving[i].localPosition = p;
                }
            }, Ease.Linear);
            potChips.AddRange(moving);
            jolt = 0.3f;
            d.Relax();
        }

        void Update()
        {
            if (props == null) return;
            jolt = Mathf.MoveTowards(jolt, 0f, Time.deltaTime * 4f);
            // 충격 시 테이블 위 소품·칩이 들썩
            props.localPosition = propsBase + Vector3.up * (Mathf.Abs(Mathf.Sin(Time.time * 55f)) * 0.02f * jolt);
        }
    }
}
