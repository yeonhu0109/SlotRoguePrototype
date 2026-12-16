using System.Collections.Generic;
using System.IO;
using SlotRogue.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SlotRogue.EditorTools
{
    /// <summary>
    /// 테이블 모듈 프리팹 3개를 (다시) 만든다. 한 번 만든 뒤에는 프리팹이 원본이다 — 손으로 고친 뒤 이걸 다시 돌리면 덮어쓴다.
    ///   Prefabs/Table/CasinoRoom.prefab  : 지하 카지노 방 (바닥·벽·천장·기둥·벽등·네온, 방 조명, 콜라이더). z &lt; -4.5는 상점 자리로 비움.
    ///   Prefabs/Table/DealerTable.prefab : TableModule + 테이블·머리 위 램프(스포트)·소품·칩 풀
    ///   Prefabs/Table/Dealer.prefab      : TableDealer 2D 빌보드 + IntentPoint / HitPoint
    /// 좌표는 프로토타입과 같다 (TableSpot = 테이블 면 중앙, y 0 = 테이블 면, 바닥 y -0.92).
    /// 그레이박스: 기본 도형 + 구운 픽셀 텍스처 머티리얼 (Art/Table).
    /// </summary>
    public static class TablePrefabBuilder
    {
        public const string PrefabDir = "Assets/_Project/Prefabs/Table";
        public const string RoomPath = PrefabDir + "/CasinoRoom.prefab";
        public const string TablePath = PrefabDir + "/DealerTable.prefab";
        public const string DealerPath = PrefabDir + "/Dealer.prefab";

        public const float FloorY = -0.92f;
        static readonly Vector3 RoomMin = new Vector3(-6f, FloorY, -9f);
        static readonly Vector3 RoomMax = new Vector3(6f, 4.2f, 5f);
        /// <summary>좌석 카메라 위치 (빌보드 쿼드의 초기 방향용 — 편집 화면에서도 정면으로 보이게).</summary>
        static readonly Vector3 Seat = new Vector3(0f, 2.3f, -3.6f);

        public static readonly Vector3 DealerPoint = new Vector3(0f, 0f, 2.4f);
        static readonly Vector3 PlayerRing = new Vector3(0f, 0f, -0.6f);
        static readonly Vector3 PotRing = new Vector3(1.7f, 0f, 0.7f);
        static readonly Vector3 DealerStacks = new Vector3(2.2f, 0f, 1.75f);
        const float ChipHeight = 0.03f, ChipSize = 0.15f;
        const int DealerChipCount = 24, MaxPlayerChips = 40, MaxPot = 30;

        // 딜러 스프라이트: 전체 높이(m)와 바닥 높이 (아래 약 0.3m는 테이블 뒤로 숨는다)
        const float DealerHeight = 1.6f, DealerBottom = -0.3f;
        const float PixelPpu = 100f / 6f;

        static System.Random rng;

        [MenuItem("SlotRogue/Table/Build Art + Prefabs")]
        public static void BuildAll()
        {
            TableArtBaker.BakeAll();
            Directory.CreateDirectory(PrefabDir);
            rng = new System.Random(7);
            Save(BuildRoom(), RoomPath);
            Save(BuildTable(), TablePath);
            Save(BuildDealer(), DealerPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[TablePrefabBuilder] 완료");
        }

        static void Save(GameObject go, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
        }

        // ───────────── 방 ─────────────

        static GameObject BuildRoom()
        {
            var root = new GameObject("CasinoRoom");
            root.AddComponent<TableRoom>();
            var so = new SerializedObject(root.GetComponent<TableRoom>());
            so.FindProperty("innerMin").vector3Value = RoomMin;
            so.FindProperty("innerMax").vector3Value = RoomMax;
            so.ApplyModifiedPropertiesWithoutUndo();

            var visual = Node(root.transform, "Visual", Vector3.zero).transform;
            var min = RoomMin;
            var max = RoomMax;
            float w = max.x - min.x, d = max.z - min.z, h = max.y - min.y;
            float cx = (min.x + max.x) * 0.5f, cz = (min.z + max.z) * 0.5f, cy = (min.y + max.y) * 0.5f;
            const float t = 0.4f;   // 벽 두께 (방 밖으로)

            // 바닥 (체크 타일: 텍스처 1장 = 1m), 천장
            var floor = Prim(PrimitiveType.Cube, visual, "Floor", new Vector3(cx, min.y - 0.1f, cz), new Vector3(w + t * 2f, 0.2f, d + t * 2f),
                TableArtBaker.Lit("Room_Floor", Color.white, 0f, 0.1f, "Floor", new Vector2(w + t * 2f, d + t * 2f)), default, false, true);
            floor.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Prim(PrimitiveType.Cube, visual, "Ceiling", new Vector3(cx, max.y + 0.1f, cz), new Vector3(w + t * 2f, 0.2f, d + t * 2f),
                TableArtBaker.Lit("Room_Ceiling", new Color(0.03f, 0.025f, 0.025f), 0f, 0f), default, false, true);

            // 벽: 어두운 벽돌 (텍스처 1장 = 2m)
            var brickX = TableArtBaker.Lit("Room_BrickX", Color.white, 0f, 0.1f, "Brick", new Vector2((w + t * 2f) / 2f, h / 2f));
            var brickZ = TableArtBaker.Lit("Room_BrickZ", Color.white, 0f, 0.1f, "Brick", new Vector2(d / 2f, h / 2f));
            Wall(visual, "WallBack", new Vector3(cx, cy, max.z + t * 0.5f), new Vector3(w + t * 2f, h, t), brickX);
            Wall(visual, "WallFront", new Vector3(cx, cy, min.z - t * 0.5f), new Vector3(w + t * 2f, h, t), brickX);
            Wall(visual, "WallLeft", new Vector3(min.x - t * 0.5f, cy, cz), new Vector3(t, h, d), brickZ);
            Wall(visual, "WallRight", new Vector3(max.x + t * 0.5f, cy, cz), new Vector3(t, h, d), brickZ);

            // 허리 높이 나무 판넬
            const float wh = 1.1f, wt = 0.08f;
            var panelX = TableArtBaker.Lit("Room_PanelX", Color.white, 0f, 0.1f, "Panel", new Vector2(w / 0.8f, wh / 0.8f));
            var panelZ = TableArtBaker.Lit("Room_PanelZ", Color.white, 0f, 0.1f, "Panel", new Vector2(d / 0.8f, wh / 0.8f));
            float py = min.y + wh * 0.5f;
            Prim(PrimitiveType.Cube, visual, "WainscotBack", new Vector3(cx, py, max.z - wt * 0.5f), new Vector3(w, wh, wt), panelX);
            Prim(PrimitiveType.Cube, visual, "WainscotFront", new Vector3(cx, py, min.z + wt * 0.5f), new Vector3(w, wh, wt), panelX);
            Prim(PrimitiveType.Cube, visual, "WainscotLeft", new Vector3(min.x + wt * 0.5f, py, cz), new Vector3(wt, wh, d), panelZ);
            Prim(PrimitiveType.Cube, visual, "WainscotRight", new Vector3(max.x - wt * 0.5f, py, cz), new Vector3(wt, wh, d), panelZ);

            // 딜러 양옆 뒤 기둥 (굵게, 충돌 있음)
            var pillar = TableArtBaker.Lit("Room_Pillar", new Color(0.75f, 0.7f, 0.7f), 0f, 0.1f, "Brick", new Vector2(0.5f, h / 2f));
            foreach (float x in new[] { -4.4f, 4.4f })
                Prim(PrimitiveType.Cube, visual, "Pillar", new Vector3(x, cy, 3.9f), new Vector3(0.8f, h, 0.8f), pillar, default, true, true);

            // 벽등: 갓 + 전구 + 후광
            var shade = TableArtBaker.Lit("Room_SconceShade", new Color(0.35f, 0.25f, 0.12f), 0.6f, 0.5f);
            var bulb = TableArtBaker.Unlit("Glow_SconceBulb", new Color(1f, 0.82f, 0.5f), "Glow");
            var halo = TableArtBaker.Unlit("Glow_SconceHalo", new Color(1f, 0.6f, 0.3f, 0.22f), "Glow");
            foreach (float x in new[] { min.x + 0.12f, max.x - 0.12f })
            {
                var pos = new Vector3(x, 2.2f, 0.5f);
                Prim(PrimitiveType.Cube, visual, "SconceBase", pos, new Vector3(0.24f, 0.36f, 0.24f), shade, default, false);
                Billboard(Glowing(visual, "SconceBulb", pos + Vector3.up * 0.25f, new Vector2(0.2f, 0.2f), bulb), false);
                Billboard(Glowing(visual, "SconceHalo", pos + Vector3.up * 0.25f, new Vector2(0.9f, 0.9f), halo), false);
            }

            // 뒷벽 네온 간판 (딜러 오른쪽 뒤)
            Glowing(visual, "NeonSign", new Vector3(2.6f, 2.5f, max.z - 0.02f), new Vector2(2.6f, 1.2f), TableArtBaker.Unlit("Glow_Neon", Color.white, "Neon"));
            Glowing(visual, "NeonSpill", new Vector3(2.6f, 2.5f, max.z - 0.03f), new Vector2(3.4f, 2.0f), TableArtBaker.Unlit("Glow_NeonSpill", new Color(0.2f, 0.85f, 0.8f, 0.08f), "Glow"));

            // 상점 자리 천장등 갓 + 전구 (상점 진열은 Shop 모듈)
            var dark = TableArtBaker.Lit("Room_LampShade", new Color(0.1f, 0.08f, 0.06f));
            Prim(PrimitiveType.Cylinder, visual, "ShopLampShade", new Vector3(0f, 3.6f, -6.8f), new Vector3(0.6f, 0.1f, 0.6f), dark, default, false);
            Billboard(Glowing(visual, "ShopBulb", new Vector3(0f, 3.48f, -6.8f), new Vector2(0.25f, 0.25f), TableArtBaker.Unlit("Glow_ShopBulb", new Color(1f, 0.85f, 0.55f), "Glow")), false);

            // 조명: 차가운 림 (딜러 등 뒤) + 양쪽 벽등 + 상점 천장등
            var lights = Node(root.transform, "Lights", Vector3.zero).transform;
            var rim = AddLight(lights, "RimLight", LightType.Directional, Vector3.zero, new Color(0.45f, 0.58f, 0.95f), 0.3f, 0f);
            rim.transform.rotation = Quaternion.Euler(25f, 160f, 0f);
            foreach (float x in new[] { -5.5f, 5.5f })
                AddLight(lights, "Sconce", LightType.Point, new Vector3(x, 2.2f, 0.5f), new Color(1f, 0.6f, 0.32f), 3f, 5f);
            AddLight(lights, "ShopLight", LightType.Point, new Vector3(0f, 3.4f, -6.8f), new Color(1f, 0.78f, 0.5f), 6f, 7f);
            return root;
        }

        static void Wall(Transform parent, string name, Vector3 center, Vector3 size, Material mat)
        {
            var go = Prim(PrimitiveType.Cube, parent, name, center, size, mat, default, false, true);
            go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // ───────────── 테이블 ─────────────

        static GameObject BuildTable()
        {
            var root = new GameObject("DealerTable");
            var module = root.AddComponent<TableModule>();

            var visual = Node(root.transform, "Visual", Vector3.zero).transform;
            const float x0 = -3.1f, x1 = 3.1f, z0 = -1.6f, z1 = 2.05f;
            float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f, w = x1 - x0, d = z1 - z0;

            // 펠트 (텍스처 1장 = 0.5m) + 나무 에이프런 + 받침
            Prim(PrimitiveType.Cube, visual, "Felt", new Vector3(cx, -0.06f, cz), new Vector3(w, 0.12f, d),
                TableArtBaker.Lit("Table_Felt", Color.white, 0f, 0.05f, "Felt", new Vector2(w * 2f, d * 2f)));
            Prim(PrimitiveType.Cube, visual, "Apron", new Vector3(cx, -0.3f, cz), new Vector3(w + 0.5f, 0.36f, d + 0.5f),
                TableArtBaker.Lit("Table_Wood", Color.white, 0f, 0.3f, "Wood", new Vector2(w, 0.5f)));
            Prim(PrimitiveType.Cube, visual, "Base", new Vector3(cx, -0.7f, cz), new Vector3(w - 1.2f, 0.5f, d - 1.0f),
                TableArtBaker.Lit("Table_Base", new Color(0.08f, 0.045f, 0.03f)));

            // 패드 레일 (가죽) + 놋쇠 띠
            var leather = TableArtBaker.Lit("Table_Leather", Color.white, 0f, 0.35f, "Leather", new Vector2(w * 2f, 1f));
            var brass = TableArtBaker.Lit("Table_Brass", Theme.Brass, 0.85f, 0.65f);
            const float rw = 0.3f, rh = 0.12f;
            Rail(visual, leather, brass, new Vector3(cx, rh * 0.5f, z0 - rw * 0.5f), new Vector3(w + rw * 2f, rh, rw), Vector3.forward);
            Rail(visual, leather, brass, new Vector3(cx, rh * 0.5f, z1 + rw * 0.5f), new Vector3(w + rw * 2f, rh, rw), Vector3.back);
            Rail(visual, leather, brass, new Vector3(x0 - rw * 0.5f, rh * 0.5f, cz), new Vector3(rw, rh, d), Vector3.right);
            Rail(visual, leather, brass, new Vector3(x1 + rw * 0.5f, rh * 0.5f, cz), new Vector3(rw, rh, d), Vector3.left);

            // 펠트 위 장식선 (딜러 쪽 호 + 베팅 원, 놋쇠빛 Unlit) — 펠트 면에 눕힌 쿼드 한 장
            var area = TableArtBaker.FeltArea;
            var lines = Glowing(visual, "FeltLines", new Vector3(area.center.x, 0.004f, area.center.y), new Vector2(area.width, area.height),
                TableArtBaker.Unlit("Glow_FeltLines", new Color(0.95f, 0.75f, 0.38f), "FeltLines"));
            lines.transform.localEulerAngles = new Vector3(90f, 0f, 0f);

            // 머리 위 램프: 갓·전선 + 빛기둥 (디더 반투명 쿼드 두 겹, 세로축 빌보드) + 먼지
            var dark = TableArtBaker.Lit("Room_LampShade", new Color(0.1f, 0.08f, 0.06f));
            Prim(PrimitiveType.Cylinder, visual, "LampShade", new Vector3(0f, 3.75f, 0.7f), new Vector3(0.9f, 0.12f, 0.9f), dark, default, false);
            Prim(PrimitiveType.Cylinder, visual, "LampCord", new Vector3(0f, 4.0f, 0.7f), new Vector3(0.05f, 0.2f, 0.05f), TableArtBaker.Lit("Table_Cord", new Color(0.05f, 0.05f, 0.05f)), default, false);
            var beamColor = new Color(1f, 0.86f, 0.62f);
            Billboard(Glowing(visual, "Beam", new Vector3(0f, 1.85f, 1.0f), new Vector2(4.6f, 3.7f), TableArtBaker.Unlit("Glow_Beam", new Color(beamColor.r, beamColor.g, beamColor.b, 0.06f), "Beam")), true);
            Billboard(Glowing(visual, "BeamCore", new Vector3(0f, 1.85f, 1.05f), new Vector2(2.4f, 3.7f), TableArtBaker.Unlit("Glow_BeamCore", new Color(beamColor.r, beamColor.g, beamColor.b, 0.05f), "Beam")), true);
            Dust(visual);

            // 머리 위 단일 스포트라이트 (테이블+딜러). URP 파이프라인에서 추가 광원 그림자를 켜면 그림자도 드리운다.
            var lights = Node(root.transform, "Lights", Vector3.zero).transform;
            var spot = AddLight(lights, "OverheadSpot", LightType.Spot, new Vector3(0f, 3.7f, 0.7f), new Color(1f, 0.82f, 0.6f), 16f, 10f);
            spot.transform.LookAt(new Vector3(0f, 0f, 1.0f));
            spot.spotAngle = 80f;
            spot.innerSpotAngle = 50f;
            spot.shadows = LightShadows.Hard;
            spot.shadowStrength = 0.85f;
            spot.shadowNormalBias = 0.3f;

            // 충돌: 테이블 전체를 덮는 박스 (바닥~레일 위)
            var col = Node(root.transform, "TableCollider", Vector3.zero).AddComponent<BoxCollider>();
            col.center = new Vector3(cx, (FloorY + rh) * 0.5f, cz);
            col.size = new Vector3(w + rw * 2f + 0.1f, rh - FloorY, d + rw * 2f + 0.1f);

            var dealerPoint = Node(root.transform, "DealerPoint", DealerPoint).transform;

            // 소품·칩 (충격 시 함께 들썩임)
            var props = Node(root.transform, "Props", Vector3.zero).transform;
            BuildDecor(Node(props, "Decor", Vector3.zero).transform);

            var chipRed = TableArtBaker.Lit("Chip_Red", new Color(0.75f, 0.08f, 0.08f), 0f, 0.4f);
            var chipBlack = TableArtBaker.Lit("Chip_Black", new Color(0.08f, 0.08f, 0.1f), 0f, 0.5f);
            var chipGold = TableArtBaker.Lit("Chip_Gold", new Color(0.95f, 0.7f, 0.25f), 0.5f, 0.5f);
            var chipSteel = TableArtBaker.Lit("Chip_Steel", new Color(0.3f, 0.45f, 0.75f), 0.2f, 0.5f);

            var playerRoot = Node(props, "PlayerChips", Vector3.zero).transform;
            var player = new List<Transform>();
            for (int i = 0; i < MaxPlayerChips; i++)
            {
                var pos = PlayerRing + StackOffset(i / 8) + Vector3.up * (ChipHeight * (i % 8 + 0.5f));
                var chip = Chip(playerRoot, pos, (i / 8) % 2 == 0 ? chipGold : chipSteel);
                chip.SetActive(i < 10);
                player.Add(chip.transform);
            }
            var potRoot = Node(props, "Pot", Vector3.zero).transform;
            var pot = new List<Transform>();
            for (int i = 0; i < MaxPot; i++)
            {
                var pos = PotRing + StackOffset(i / 6) + Vector3.up * (ChipHeight * (i % 6 + 0.5f));
                var chip = Chip(potRoot, pos, i % 2 == 0 ? chipRed : chipBlack);
                chip.SetActive(i < 4);
                pot.Add(chip.transform);
            }
            var dealerRoot = Node(props, "DealerChips", Vector3.zero).transform;
            var dealer = new List<Transform>();
            for (int i = 0; i < DealerChipCount; i++)
            {
                int stack = i / 8, level = i % 8;
                var pos = DealerStacks + new Vector3(stack * 0.17f - 0.17f, ChipHeight * (level + 0.5f), stack % 2 * 0.08f);
                dealer.Add(Chip(dealerRoot, pos, stack == 1 ? chipBlack : chipRed).transform);
            }

            var so = new SerializedObject(module);
            so.FindProperty("order").intValue = 0;
            so.FindProperty("overheadSpot").objectReferenceValue = spot;
            so.FindProperty("props").objectReferenceValue = props;
            so.FindProperty("dealerPoint").objectReferenceValue = dealerPoint;
            SetArray(so.FindProperty("playerChips"), player);
            SetArray(so.FindProperty("potChips"), pot);
            SetArray(so.FindProperty("dealerChips"), dealer);
            so.ApplyModifiedPropertiesWithoutUndo();
            return root;
        }

        static void Rail(Transform parent, Material leather, Material brass, Vector3 center, Vector3 size, Vector3 inward)
        {
            Prim(PrimitiveType.Cube, parent, "Rail", center, size, leather);
            // 펠트 쪽 가장자리의 놋쇠 띠
            var stripSize = inward.x != 0f ? new Vector3(0.05f, size.y * 0.6f, size.z) : new Vector3(size.x, size.y * 0.6f, 0.05f);
            var offset = new Vector3(inward.x * (size.x * 0.5f), -size.y * 0.15f, inward.z * (size.z * 0.5f));
            Prim(PrimitiveType.Cube, parent, "Brass", center + offset, stripSize, brass);
        }

        static void BuildDecor(Transform decor)
        {
            // 재떨이 + 불씨 + 연기 (딜러 왼쪽 앞)
            var ashtray = Node(decor, "Ashtray", new Vector3(-2.5f, 0f, 1.55f)).transform;
            Prim(PrimitiveType.Cylinder, ashtray, "Bowl", new Vector3(0f, 0.03f, 0f), new Vector3(0.36f, 0.03f, 0.36f), TableArtBaker.Lit("Prop_AshBowl", new Color(0.2f, 0.22f, 0.24f), 0.2f, 0.8f));
            Prim(PrimitiveType.Cylinder, ashtray, "Ash", new Vector3(0f, 0.062f, 0f), new Vector3(0.26f, 0.004f, 0.26f), TableArtBaker.Lit("Prop_Ash", new Color(0.22f, 0.2f, 0.19f)));
            Prim(PrimitiveType.Cylinder, ashtray, "Butt", new Vector3(0.06f, 0.08f, -0.02f), new Vector3(0.035f, 0.08f, 0.035f), TableArtBaker.Lit("Prop_Butt", new Color(0.9f, 0.85f, 0.78f)), new Vector3(0f, 0f, 80f));
            var emberPos = new Vector3(-0.03f, 0.08f, -0.02f);
            Billboard(Glowing(ashtray, "Ember", emberPos, new Vector2(0.1f, 0.1f), TableArtBaker.Unlit("Glow_Ember", new Color(1f, 0.45f, 0.1f), "Glow")), false);
            Billboard(Glowing(ashtray, "EmberGlow", emberPos, new Vector2(0.25f, 0.25f), TableArtBaker.Unlit("Glow_EmberHalo", new Color(1f, 0.4f, 0.1f, 0.4f), "Glow")), false);
            Smoke(ashtray, emberPos);

            // 리볼버 (러시안 룰렛) — 플레이어 오른쪽 앞
            var gun = Node(decor, "Revolver", new Vector3(1.5f, 0.05f, -0.9f)).transform;
            gun.localEulerAngles = new Vector3(0f, -145f, 0f);
            var steel = TableArtBaker.Lit("Prop_GunSteel", new Color(0.3f, 0.3f, 0.33f), 0.8f, 0.6f);
            Prim(PrimitiveType.Cylinder, gun, "Barrel", new Vector3(0.26f, 0.03f, 0f), new Vector3(0.06f, 0.18f, 0.06f), steel, new Vector3(0f, 0f, 90f));
            Prim(PrimitiveType.Cylinder, gun, "Drum", new Vector3(0f, 0.025f, 0f), new Vector3(0.15f, 0.06f, 0.15f), steel, new Vector3(0f, 0f, 90f));
            Prim(PrimitiveType.Cube, gun, "Frame", new Vector3(-0.1f, 0.015f, 0f), new Vector3(0.14f, 0.08f, 0.06f), steel);
            Prim(PrimitiveType.Cube, gun, "Grip", new Vector3(-0.22f, 0f, 0f), new Vector3(0.2f, 0.06f, 0.07f), TableArtBaker.Lit("Prop_GunGrip", Color.white, 0f, 0.1f, "Wood"));
            var bullet = TableArtBaker.Lit("Prop_Bullet", new Color(0.95f, 0.7f, 0.25f), 0.5f, 0.5f);
            for (int i = 0; i < 2; i++)
                Prim(PrimitiveType.Capsule, decor, "Bullet", new Vector3(1.1f + i * 0.1f, 0.02f, -1.1f - i * 0.04f), new Vector3(0.04f, 0.05f, 0.04f), bullet, new Vector3(90f, 20f * i, 0f));

            // 카드 더미 (딜러 오른쪽)
            var deck = Node(decor, "Deck", new Vector3(2.6f, 0f, 1.0f)).transform;
            deck.localEulerAngles = new Vector3(0f, -12f, 0f);
            var cardBack = TableArtBaker.Lit("Prop_CardBack", new Color(0.55f, 0.06f, 0.08f), 0f, 0.4f);
            var cardEdge = TableArtBaker.Lit("Prop_CardEdge", new Color(0.85f, 0.83f, 0.76f), 0f, 0.3f);
            Prim(PrimitiveType.Cube, deck, "Stack", new Vector3(0f, 0.04f, 0f), new Vector3(0.2f, 0.08f, 0.28f), cardEdge);
            Prim(PrimitiveType.Cube, deck, "Top", new Vector3(0f, 0.081f, 0f), new Vector3(0.2f, 0.003f, 0.28f), cardBack);
            for (int i = 0; i < 3; i++)
                Prim(PrimitiveType.Cube, deck, "Spread", new Vector3(-0.32f - i * 0.08f, 0.003f + i * 0.002f, 0.1f + i * 0.05f),
                    new Vector3(0.2f, 0.003f, 0.28f), cardBack, new Vector3(0f, 25f + i * 12f, 0f), false);

            // 장식용 칩 더미 (테이블 오른쪽 가장자리 — 왼쪽은 슬롯 머신 자리)
            var black = TableArtBaker.Lit("Chip_Black", new Color(0.08f, 0.08f, 0.1f), 0f, 0.5f);
            var red = TableArtBaker.Lit("Chip_Red", new Color(0.75f, 0.08f, 0.08f), 0f, 0.4f);
            var steelChip = TableArtBaker.Lit("Chip_Steel", new Color(0.3f, 0.45f, 0.75f), 0.2f, 0.5f);
            var ivory = TableArtBaker.Lit("Chip_Ivory", new Color(0.85f, 0.82f, 0.74f), 0f, 0.4f);
            Stack(decor, new Vector3(2.75f, 0f, 0.2f), 7, black, ivory);
            Stack(decor, new Vector3(2.6f, 0f, 0.38f), 4, red, ivory);
            Stack(decor, new Vector3(2.8f, 0f, -0.5f), 5, steelChip, ivory);
        }

        static void Stack(Transform parent, Vector3 pos, int count, Material a, Material b)
        {
            for (int i = 0; i < count; i++)
                Chip(parent, pos + new Vector3(Range(-0.006f, 0.006f), ChipHeight * (i + 0.5f), Range(-0.006f, 0.006f)), i % 3 == 2 ? b : a);
        }

        static GameObject Chip(Transform parent, Vector3 localPos, Material mat) =>
            Prim(PrimitiveType.Cylinder, parent, "Chip", localPos, new Vector3(ChipSize, ChipHeight * 0.5f, ChipSize), mat, new Vector3(0f, Range(0f, 360f), 0f));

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

        static float Range(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        // ───────────── 딜러 ─────────────

        static GameObject BuildDealer()
        {
            var root = new GameObject("Dealer");
            var dealer = root.AddComponent<TableDealer>();
            var body = Node(root.transform, "Body", Vector3.zero).transform;
            var visual = Node(body, "Visual", Vector3.zero).transform;

            var spriteMat = TableArtBaker.Unlit("Sprite_Unlit", Color.white);
            var frames = new Sprite[TableArtBaker.DealerFrames];
            for (int i = 0; i < frames.Length; i++) frames[i] = TableArtBaker.SpriteAsset($"DealerFallback_{i}");

            // 스프라이트 크기: 39픽셀 = DealerHeight m
            float unit = DealerHeight / (TableArtBaker.DealerHeight / PixelPpu);
            var spriteGo = Node(visual, "Sprite", new Vector3(0f, DealerBottom + DealerHeight * 0.5f, 0f));
            spriteGo.transform.localScale = Vector3.one * unit;
            var sprite = AddSprite(spriteGo, frames[0], spriteMat, 10, Color.white);

            var barrier = AddSprite(Node(spriteGo.transform, "Barrier", SpritePx(15f, 21.5f)), TableArtBaker.SpriteAsset("DealerBarrier"), spriteMat, 9, new Color(1f, 1f, 1f, 0f));
            var eyeL = AddSprite(Node(spriteGo.transform, "EyeL", SpritePx(12.5f, 33.5f)), TableArtBaker.SpriteAsset("Pixel"), spriteMat, 11, new Color(1f, 0.1f, 0.1f));
            var eyeR = AddSprite(Node(spriteGo.transform, "EyeR", SpritePx(16.5f, 33.5f)), TableArtBaker.SpriteAsset("Pixel"), spriteMat, 11, new Color(1f, 0.1f, 0.1f));
            eyeL.gameObject.SetActive(false);
            eyeR.gameObject.SetActive(false);
            var flame = AddSprite(Node(spriteGo.transform, "Burn", SpritePx(3f, 15f)), TableArtBaker.SpriteAsset("DealerBurn"), spriteMat, 12, new Color(1f, 1f, 1f, 0f));

            // 다른 모듈이 읽는 지점: 의도 아이콘(머리 위 약간 오른쪽), 피해 숫자(가슴)
            var intent = Node(body, "IntentPoint", new Vector3(0.6f, DealerBottom + DealerHeight + 0.15f, 0f)).transform;
            var hit = Node(body, "HitPoint", new Vector3(0f, DealerBottom + DealerHeight * 0.55f, -0.05f)).transform;

            var so = new SerializedObject(dealer);
            so.FindProperty("body").objectReferenceValue = body;
            so.FindProperty("sprite").objectReferenceValue = sprite;
            so.FindProperty("barrier").objectReferenceValue = barrier;
            so.FindProperty("flame").objectReferenceValue = flame;
            SetArray(so.FindProperty("eyes"), new Object[] { eyeL, eyeR });
            so.FindProperty("intentPoint").objectReferenceValue = intent;
            so.FindProperty("hitPoint").objectReferenceValue = hit;
            SetArray(so.FindProperty("fallbackFrames"), frames);
            so.ApplyModifiedPropertiesWithoutUndo();
            return root;
        }

        /// <summary>스프라이트 로컬 좌표 ← 딜러 스프라이트 픽셀 (중앙 피벗, 1픽셀 = 1/PPU).</summary>
        static Vector3 SpritePx(float x, float y) =>
            new Vector3((x - TableArtBaker.DealerWidth * 0.5f) / PixelPpu, (y - TableArtBaker.DealerHeight * 0.5f) / PixelPpu, 0f);

        static SpriteRenderer AddSprite(GameObject go, Sprite sprite, Material mat, int order, Color color)
        {
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = sprite;
            r.sharedMaterial = mat;
            r.sortingOrder = order;
            r.color = color;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        // ───────────── 파티클 ─────────────

        static void Dust(Transform parent)
        {
            var go = Node(parent, "Dust", new Vector3(0f, 1.9f, 1.0f));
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
            FadeInOut(ps, 0.3f, 0.7f);
            ParticleLook(go, TableArtBaker.Unlit("Glow_Particle", Color.white, "Glow"));
        }

        static void Smoke(Transform parent, Vector3 pos)
        {
            var go = Node(parent, "Smoke", pos + Vector3.up * 0.02f);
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
            FadeInOut(ps, 0.15f, 0.15f);
            ParticleLook(go, TableArtBaker.Unlit("Glow_Particle", Color.white, "Glow"));
        }

        static void FadeInOut(ParticleSystem ps, float inEnd, float outStart)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, inEnd), new GradientAlphaKey(1f, Mathf.Max(inEnd, outStart)), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
        }

        static void ParticleLook(GameObject go, Material mat)
        {
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        // ───────────── 공용 ─────────────

        static GameObject Node(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go;
        }

        /// <summary>기본 도형. collide면 기본 콜라이더(1인칭 CharacterController 충돌용)를 남긴다.</summary>
        static GameObject Prim(PrimitiveType type, Transform parent, string name, Vector3 localPos, Vector3 scale,
            Material mat, Vector3 euler = default, bool shadows = true, bool collide = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (!collide)
            {
                var col = go.GetComponent<Collider>();
                if (col != null) Object.DestroyImmediate(col);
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

        /// <summary>그림자를 드리우지도 받지도 않는 Unlit 쿼드.</summary>
        static GameObject Glowing(Transform parent, string name, Vector3 localPos, Vector2 size, Material mat)
        {
            var go = Prim(PrimitiveType.Quad, parent, name, localPos, new Vector3(size.x, size.y, 1f), mat, default, false);
            go.GetComponent<Renderer>().receiveShadows = false;
            return go;
        }

        /// <summary>카메라를 바라보는 쿼드로. 편집 화면에서도 좌석 시점에서 정면으로 보이게 초기 방향을 맞춘다.</summary>
        static void Billboard(GameObject go, bool yawOnly)
        {
            var b = go.AddComponent<TableBillboard>();
            var so = new SerializedObject(b);
            so.FindProperty("yawOnly").boolValue = yawOnly;
            so.ApplyModifiedPropertiesWithoutUndo();
            var dir = go.transform.position - Seat;
            if (yawOnly) dir.y = 0f;
            if (dir.sqrMagnitude > 1e-6f) go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        }

        static Light AddLight(Transform parent, string name, LightType type, Vector3 pos, Color color, float intensity, float range)
        {
            var l = Node(parent, name, pos).AddComponent<Light>();
            l.type = type;
            l.color = color;
            l.intensity = intensity;
            if (range > 0f) l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        static void SetArray<T>(SerializedProperty prop, IList<T> items) where T : Object
        {
            prop.arraySize = items.Count;
            for (int i = 0; i < items.Count; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }
    }
}
