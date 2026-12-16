using System.Collections;
using System.Collections.Generic;
using SlotRogue.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace SlotRogue.View
{
    /// <summary>
    /// 방·테이블·조명·소품·딜러. 지하 카지노: 머리 위 스포트라이트 하나(그림자), 차가운 앰비언트/림 라이트,
    /// 녹색 펠트 + 가죽/놋쇠 레일, 칩 더미, 딜러 3종(층별 실루엣).
    /// 테이블 왼쪽 SlotAnchor 주변(월드 x -2.3~-0.4, z -0.4~0.9, 높이 1.5)은 슬롯 머신 자리라 비워 둔다.
    /// </summary>
    public sealed class TableView : GameModule
    {
        static readonly Vector3 PlayerRing = new Vector3(0f, 0f, 0.35f);
        static readonly Vector3 PotRing = new Vector3(1.7f, 0f, 0.7f);
        static readonly Vector3 DealerStacks = new Vector3(2.3f, 0f, 1.92f);
        const float ChipHeight = 0.018f;
        const int DealerChipCount = 24;

        TableDealer dealer;
        Transform props, potRoot, playerChipRoot, dealerChipRoot;
        Vector3 propsBase;
        float jolt;
        readonly List<GameObject> playerChips = new List<GameObject>();
        readonly List<Transform> potChips = new List<Transform>();
        readonly List<Transform> dealerChips = new List<Transform>();
        Material chipRed, chipBlack, chipGold, chipSteel, chipIvory;

        /// <summary>HUD가 의도 아이콘을 띄울 월드 위치 (딜러 머리 위).</summary>
        public Vector3 IntentWorldPosition => dealer != null && dealer.IntentAnchor != null
            ? dealer.IntentAnchor.position : Rig.DealerAnchor.position + Vector3.up * 1.95f;

        /// <summary>적 피해 숫자를 띄울 월드 위치 (딜러 얼굴 앞).</summary>
        public Vector3 HitWorldPosition => dealer != null && dealer.HitAnchor != null
            ? dealer.HitAnchor.position : Rig.DealerAnchor.position + Vector3.up * 1.3f;

        /// <summary>0이면 딜러가 없음(등장 전/쓰러짐). HUD 의도 아이콘 표시용.</summary>
        public float DealerPresence => dealer != null && dealer.gameObject.activeInHierarchy ? dealer.Presence : 0f;

        // ───────────── 생성 ─────────────

        protected override void Build()
        {
            chipRed = TableArt.Lit(new Color(0.6f, 0.05f, 0.07f), 0f, 0.55f);
            chipBlack = TableArt.Lit(new Color(0.05f, 0.05f, 0.06f), 0f, 0.6f);
            chipGold = TableArt.Lit(new Color(0.85f, 0.62f, 0.22f), 0.6f, 0.6f);
            chipSteel = TableArt.Lit(new Color(0.28f, 0.38f, 0.55f), 0.3f, 0.6f);
            chipIvory = TableArt.Lit(new Color(0.8f, 0.77f, 0.7f), 0f, 0.5f);

            BuildLighting();
            BuildRoom();
            BuildTable();
            BuildProps();
        }

        void BuildLighting()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.05f, 0.055f, 0.075f);
            RenderSettings.skybox = null;
            RenderSettings.fog = false;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = ReflectionCube();
            RenderSettings.reflectionIntensity = 1f;
            QualitySettings.shadowDistance = 14f;

            // 머리 위 단일 스포트라이트 (유일한 그림자 광원)
            var spotGo = new GameObject("OverheadSpot");
            spotGo.transform.SetParent(Rig.TableRoot, false);
            spotGo.transform.position = new Vector3(0f, 3.6f, 0.75f);
            spotGo.transform.LookAt(new Vector3(0f, 0f, 0.95f));
            var spot = spotGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.range = 9f;
            spot.spotAngle = 74f;
            spot.intensity = 3.5f;
            spot.color = new Color(1f, 0.85f, 0.66f);
            spot.shadows = LightShadows.Soft;
            spot.shadowStrength = 0.88f;
            spot.shadowNormalBias = 0.3f;

            // 차가운 림 라이트 (딜러 등 뒤에서)
            var rimGo = new GameObject("RimLight");
            rimGo.transform.SetParent(Rig.TableRoot, false);
            rimGo.transform.rotation = Quaternion.Euler(12f, 160f, 0f);
            var rim = rimGo.AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.intensity = 0.4f;
            rim.color = new Color(0.45f, 0.6f, 0.95f);
            rim.shadows = LightShadows.None;
        }

        /// <summary>금속(놋쇠/칩) 반사용 작은 큐브맵: 위쪽만 따뜻하게 밝고 나머지는 어둠.</summary>
        static Cubemap ReflectionCube()
        {
            const int n = 16;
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
                        // 측면: 위쪽 가장자리로 갈수록 살짝 밝게 (cubemap 측면은 y가 아래로 증가)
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
            var floor = TableArt.Prim(PrimitiveType.Plane, room, "Floor", new Vector3(0f, -0.92f, 4f), new Vector3(6f, 1f, 6f),
                TableArt.Lit(new Color(0.03f, 0.028f, 0.028f), 0f, 0.3f, TableArt.Leather, new Vector2(20f, 20f)));
            floor.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            TableArt.Prim(PrimitiveType.Quad, room, "BackWall", new Vector3(0f, 2.5f, 9.5f), new Vector3(40f, 9f, 1f),
                TableArt.Lit(new Color(0.06f, 0.05f, 0.05f), 0f, 0.1f), default, false);

            // 어둠 속 기둥 실루엣
            var pillar = TableArt.Lit(new Color(0.05f, 0.045f, 0.045f), 0f, 0.2f);
            TableArt.Prim(PrimitiveType.Cube, room, "PillarL", new Vector3(-4.4f, 2f, 5.2f), new Vector3(0.7f, 6f, 0.7f), pillar);
            TableArt.Prim(PrimitiveType.Cube, room, "PillarR", new Vector3(4.6f, 2f, 5.6f), new Vector3(0.7f, 6f, 0.7f), pillar);

            // 먼 곳의 다른 테이블 조명들 (보케)
            var bokeh = new[]
            {
                (new Vector3(-6.2f, 1.1f, 8.6f), 2.0f, new Color(1f, 0.62f, 0.3f, 0.08f)),
                (new Vector3(-3.1f, 1.9f, 8.8f), 1.0f, new Color(1f, 0.7f, 0.4f, 0.06f)),
                (new Vector3(-2.2f, 0.6f, 8.2f), 0.8f, new Color(0.3f, 0.9f, 0.85f, 0.05f)),
                (new Vector3(3.6f, 0.9f, 8.4f), 1.1f, new Color(0.9f, 0.15f, 0.15f, 0.06f)),
                (new Vector3(6.4f, 0.9f, 8.7f), 2.1f, new Color(1f, 0.6f, 0.28f, 0.08f)),
                (new Vector3(5.2f, 2.4f, 9.0f), 0.9f, new Color(1f, 0.8f, 0.5f, 0.05f)),
                (new Vector3(-7.5f, 2.6f, 9.0f), 1.2f, new Color(0.4f, 0.55f, 1f, 0.04f)),
            };
            foreach (var (pos, size, color) in bokeh)
                Billboard(TableArt.Glow(room, "Bokeh", pos, new Vector2(size, size), TableArt.Unlit(color, TableArt.GlowTexture)));

            // 먼 테이블 위 매달린 전등 (작은 전구 + 희미한 빛기둥)
            foreach (var (pos, tint) in new[] { (new Vector3(-6.0f, 2.5f, 8.4f), new Color(1f, 0.75f, 0.45f)), (new Vector3(6.2f, 2.6f, 8.6f), new Color(1f, 0.72f, 0.42f)) })
            {
                Billboard(TableArt.Glow(room, "Bulb", pos, new Vector2(0.18f, 0.18f), TableArt.Unlit(new Color(tint.r, tint.g, tint.b, 0.9f), TableArt.GlowTexture)));
                Billboard(TableArt.Glow(room, "BulbHalo", pos, new Vector2(0.9f, 0.9f), TableArt.Unlit(new Color(tint.r, tint.g, tint.b, 0.25f), TableArt.GlowTexture)));
                var beam = TableArt.Glow(room, "FarBeam", pos + Vector3.down * 1.75f, new Vector2(2.2f, 3.5f), TableArt.Unlit(new Color(tint.r, tint.g, tint.b, 0.06f), TableArt.Beam));
                beam.AddComponent<TableBillboard>().YawOnly = true;
                TableArt.Prim(PrimitiveType.Cylinder, room, "Shade", pos + Vector3.up * 0.08f, new Vector3(0.5f, 0.06f, 0.5f), TableArt.Lit(new Color(0.08f, 0.07f, 0.06f)), default, false);
            }

            // 머리 위 전등의 빛기둥 (반투명 쿼드 두 겹) + 먼지
            var beamColor = new Color(1f, 0.86f, 0.62f);
            var outer = TableArt.Glow(room, "Beam", new Vector3(0f, 1.85f, 0.95f), new Vector2(4.6f, 3.7f), TableArt.Unlit(new Color(beamColor.r, beamColor.g, beamColor.b, 0.07f), TableArt.Beam));
            outer.AddComponent<TableBillboard>().YawOnly = true;
            var core = TableArt.Glow(room, "BeamCore", new Vector3(0f, 1.85f, 1.0f), new Vector2(2.6f, 3.7f), TableArt.Unlit(new Color(beamColor.r, beamColor.g, beamColor.b, 0.05f), TableArt.Beam));
            core.AddComponent<TableBillboard>().YawOnly = true;
            Dust(room);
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
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.03f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.9f, 0.75f, 0.35f), new Color(1f, 0.95f, 0.85f, 0.15f));
            main.maxParticles = 150;
            var emission = ps.emission;
            emission.rateOverTime = 14f;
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
            r.sharedMaterial = TableArt.Unlit(Color.white, TableArt.GlowTexture);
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
            var felt = TableArt.Lit(Theme.Felt, 0f, 0.08f, TableArt.Felt, new Vector2(5f, 3f));
            TableArt.Prim(PrimitiveType.Cube, table, "Felt", new Vector3(cx, -0.06f, cz), new Vector3(w, 0.12f, d), felt);

            // 테이블 몸통 (펠트 아래 나무 에이프런)
            var wood = TableArt.Lit(new Color(0.3f, 0.15f, 0.08f), 0f, 0.45f, TableArt.Wood, new Vector2(6f, 1f));
            TableArt.Prim(PrimitiveType.Cube, table, "Apron", new Vector3(cx, -0.3f, cz), new Vector3(w + 0.5f, 0.36f, d + 0.5f), wood);
            TableArt.Prim(PrimitiveType.Cube, table, "Base", new Vector3(cx, -0.65f, cz), new Vector3(w - 1.2f, 0.6f, d - 1.0f), TableArt.Lit(new Color(0.06f, 0.035f, 0.025f)));

            // 패드 레일 (가죽) + 놋쇠 띠
            var leather = TableArt.Lit(new Color(0.2f, 0.07f, 0.05f), 0f, 0.5f, TableArt.Leather, new Vector2(8f, 1f));
            var brass = TableArt.Lit(Theme.Brass, 0.9f, 0.72f);
            const float rw = 0.26f, rh = 0.09f;
            Rail(table, leather, brass, new Vector3(cx, rh * 0.5f, z0 - rw * 0.5f), new Vector3(w + rw * 2f, rh, rw), Vector3.forward);
            Rail(table, leather, brass, new Vector3(cx, rh * 0.5f, z1 + rw * 0.5f), new Vector3(w + rw * 2f, rh, rw), Vector3.back);
            Rail(table, leather, brass, new Vector3(x0 - rw * 0.5f, rh * 0.5f, cz), new Vector3(rw, rh, d), Vector3.right);
            Rail(table, leather, brass, new Vector3(x1 + rw * 0.5f, rh * 0.5f, cz), new Vector3(rw, rh, d), Vector3.left);

            // 펠트 위 장식선 (Unlit 놋쇠빛)
            var line = TableArt.Unlit(new Color(0.95f, 0.75f, 0.38f, 0.38f));
            var faint = TableArt.Unlit(new Color(0.95f, 0.75f, 0.38f, 0.2f));
            var deco = new Vector3(0f, 0.003f, 2.35f);
            TableArt.Glow(table, "ArcInner", deco, Vector2.one, line, TableArt.FlatArc(2.2f, 2.225f, 192f, 348f, 64));
            TableArt.Glow(table, "ArcOuter", deco, Vector2.one, faint, TableArt.FlatArc(2.48f, 2.49f, 194f, 346f, 64));
            foreach (float a in new[] { 205f, 222f, 318f, 335f })
            {
                float rad = a * Mathf.Deg2Rad;
                var pos = deco + new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad)) * 2.35f;
                var dia = TableArt.Glow(table, "Diamond", pos, new Vector2(0.09f, 0.13f), TableArt.Unlit(new Color(0.95f, 0.75f, 0.38f, 0.45f), HudArt.Diamond.texture));
                dia.transform.localEulerAngles = new Vector3(90f, -a + 90f, 0f);
            }
            foreach (var ring in new[] { PlayerRing, PotRing })
            {
                TableArt.Glow(table, "BetRing", ring + Vector3.up * 0.003f, Vector2.one, line, TableArt.FlatArc(0.3f, 0.318f, 0f, 360f, 48));
                TableArt.Glow(table, "BetRingInner", ring + Vector3.up * 0.003f, Vector2.one, faint, TableArt.FlatArc(0.255f, 0.262f, 0f, 360f, 48));
            }
            // 딜러 앞 칩 트레이 자리 표시
            TableArt.Glow(table, "TrayLine", new Vector3(0f, 0.003f, 1.75f), new Vector2(4.6f, 0.012f), faint).transform.localEulerAngles = new Vector3(90f, 0f, 0f);
        }

        static void Rail(Transform parent, Material leather, Material brass, Vector3 center, Vector3 size, Vector3 inward)
        {
            TableArt.Prim(PrimitiveType.Cube, parent, "Rail", center, size, leather);
            // 펠트 쪽 가장자리의 얇은 놋쇠 띠
            var stripSize = inward.x != 0f ? new Vector3(0.025f, size.y * 0.6f, size.z) : new Vector3(size.x, size.y * 0.6f, 0.025f);
            var offset = new Vector3(inward.x * (size.x * 0.5f), -size.y * 0.15f, inward.z * (size.z * 0.5f));
            TableArt.Prim(PrimitiveType.Cube, parent, "Brass", center + offset, stripSize, brass);
        }

        void BuildProps()
        {
            props = new GameObject("Props").transform;
            props.SetParent(Rig.TableRoot, false);
            propsBase = props.localPosition;

            // 재떨이 + 담배 + 불씨 + 연기
            var ashtray = new GameObject("Ashtray").transform;
            ashtray.SetParent(props, false);
            ashtray.localPosition = new Vector3(-2.35f, 0f, 1.5f);
            var glass = TableArt.Lit(new Color(0.12f, 0.13f, 0.14f), 0.2f, 0.9f);
            TableArt.Prim(PrimitiveType.Cylinder, ashtray, "Bowl", new Vector3(0f, 0.025f, 0f), new Vector3(0.3f, 0.025f, 0.3f), glass);
            TableArt.Prim(PrimitiveType.Cylinder, ashtray, "Ash", new Vector3(0f, 0.052f, 0f), new Vector3(0.22f, 0.003f, 0.22f), TableArt.Lit(new Color(0.18f, 0.17f, 0.16f)));
            TableArt.Prim(PrimitiveType.Cylinder, ashtray, "Butt", new Vector3(0.05f, 0.065f, -0.02f), new Vector3(0.022f, 0.06f, 0.022f), TableArt.Lit(new Color(0.85f, 0.8f, 0.72f)), new Vector3(0f, 0f, 80f));
            var ember = TableArt.Prim(PrimitiveType.Sphere, ashtray, "Ember", new Vector3(-0.015f, 0.065f, -0.02f), Vector3.one * 0.022f, TableArt.Unlit(new Color(1f, 0.4f, 0.1f)), default, false);
            Billboard(TableArt.Glow(ashtray, "EmberGlow", ember.transform.localPosition, new Vector2(0.14f, 0.14f), TableArt.Unlit(new Color(1f, 0.4f, 0.1f, 0.55f), TableArt.GlowTexture)));
            Smoke(ashtray, ember.transform.localPosition);

            // 리볼버 (러시안 룰렛)
            var gun = new GameObject("Revolver").transform;
            gun.SetParent(props, false);
            gun.localPosition = new Vector3(1.45f, 0.035f, -0.2f);
            gun.localEulerAngles = new Vector3(0f, -145f, 0f);
            var steel = TableArt.Lit(new Color(0.22f, 0.22f, 0.24f), 0.85f, 0.75f);
            TableArt.Prim(PrimitiveType.Cylinder, gun, "Barrel", new Vector3(0.2f, 0.02f, 0f), new Vector3(0.035f, 0.14f, 0.035f), steel, new Vector3(0f, 0f, 90f));
            TableArt.Prim(PrimitiveType.Cylinder, gun, "Drum", new Vector3(0.0f, 0.015f, 0f), new Vector3(0.1f, 0.045f, 0.1f), steel, new Vector3(0f, 0f, 90f));
            TableArt.Prim(PrimitiveType.Cube, gun, "Frame", new Vector3(-0.07f, 0.01f, 0f), new Vector3(0.1f, 0.06f, 0.04f), steel);
            TableArt.Prim(PrimitiveType.Cube, gun, "Grip", new Vector3(-0.15f, -0.005f, 0f), new Vector3(0.16f, 0.045f, 0.05f), TableArt.Lit(new Color(0.3f, 0.14f, 0.07f), 0f, 0.6f, TableArt.Wood), new Vector3(0f, 0f, 0f));
            for (int i = 0; i < 2; i++)
                TableArt.Prim(PrimitiveType.Capsule, props, "Bullet", new Vector3(1.12f + i * 0.07f, 0.014f, -0.38f - i * 0.03f), new Vector3(0.025f, 0.035f, 0.025f), chipGold, new Vector3(90f, 20f * i, 0f));

            // 카드 더미 (딜러 오른쪽)
            var deck = new GameObject("Deck").transform;
            deck.SetParent(props, false);
            deck.localPosition = new Vector3(2.5f, 0f, 1.25f);
            deck.localEulerAngles = new Vector3(0f, -12f, 0f);
            var cardBack = TableArt.Lit(new Color(0.42f, 0.05f, 0.07f), 0f, 0.5f);
            var cardEdge = TableArt.Lit(new Color(0.8f, 0.78f, 0.72f), 0f, 0.3f);
            TableArt.Prim(PrimitiveType.Cube, deck, "Stack", new Vector3(0f, 0.035f, 0f), new Vector3(0.16f, 0.07f, 0.23f), cardEdge);
            TableArt.Prim(PrimitiveType.Cube, deck, "Top", new Vector3(0f, 0.0705f, 0f), new Vector3(0.16f, 0.002f, 0.23f), cardBack);
            for (int i = 0; i < 3; i++)
            {
                var c = TableArt.Prim(PrimitiveType.Cube, deck, "Spread", new Vector3(-0.28f - i * 0.06f, 0.002f + i * 0.0015f, 0.1f + i * 0.04f),
                    new Vector3(0.16f, 0.002f, 0.23f), cardBack, new Vector3(0f, 25f + i * 12f, 0f));
                c.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            // 장식용 칩 더미 (테이블 가장자리)
            Stack(props, new Vector3(-2.65f, 0f, 1.0f), 7, chipBlack, chipIvory);
            Stack(props, new Vector3(-2.52f, 0f, 1.12f), 4, chipRed, chipIvory);
            Stack(props, new Vector3(2.7f, 0f, 0.6f), 5, chipSteel, chipIvory);

            // 딜러 칩 더미 (판돈을 올릴 때 여기서 밀어 보낸다)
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
                Chip(parent, pos + new Vector3(Random.Range(-0.004f, 0.004f), ChipHeight * (i + 0.5f), Random.Range(-0.004f, 0.004f)), i % 3 == 2 ? b : a);
        }

        GameObject Chip(Transform parent, Vector3 localPos, Material mat)
        {
            var go = TableArt.Prim(PrimitiveType.Cylinder, parent, "Chip", localPos, new Vector3(0.1f, ChipHeight * 0.5f, 0.1f), mat);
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
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.14f);
            main.startColor = new Color(0.75f, 0.75f, 0.8f, 0.1f);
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
            r.sharedMaterial = TableArt.Unlit(Color.white, TableArt.GlowTexture);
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
                case 1: return new Vector3(0.11f, 0f, 0.035f);
                case 2: return new Vector3(-0.1f, 0f, 0.05f);
                case 3: return new Vector3(0.02f, 0f, -0.1f);
                case 4: return new Vector3(-0.06f, 0f, -0.08f);
                default: return new Vector3(0.09f, 0f, -0.07f);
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
                var pos = DealerStacks + new Vector3(stack * 0.11f - 0.11f, ChipHeight * (level + 0.5f), stack % 2 * 0.06f);
                dealerChips.Add(Chip(dealerChipRoot, pos, stack == 1 ? chipBlack : chipRed).transform);
            }
        }

        void SyncPlayerChips(int chips)
        {
            int n = Mathf.Clamp(chips, 0, 40);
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
            int n = Mathf.Clamp(strength, 0, 30);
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
            dealer = TableDealer.Create(Rig.DealerAnchor, Game.Run.Floor);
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
                if (potChips.Count != Mathf.Clamp(b.Enemy.Strength, 0, 30)) SyncPot(b.Enemy.Strength);
            });
        }

        /// <summary>판돈 올리기: 딜러가 자기 칩 더미에서 칩을 집어 판돈 원으로 밀어 보낸다.</summary>
        IEnumerator PushChips(TableDealer d, int amount)
        {
            int count = Mathf.Clamp(Mathf.Min(amount, 30 - potChips.Count), 0, 30);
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

            var grab = Rig.TableRoot.TransformPoint(DealerStacks + new Vector3(0f, 0.05f, -0.12f));
            var drop = Rig.TableRoot.TransformPoint(PotRing + new Vector3(0f, 0.05f, 0.24f));
            d.LeanTo(9f, 8f);
            yield return d.ReachRight(grab, 0.16f, Ease.OutQuad);
            // 손으로 밀어 보내며 칩이 미끄러져 간다 (위로 살짝 뜨며 한 장씩 시차)
            yield return Tween.Run(0.34f, k =>
            {
                d.SetHandRWorld(Vector3.Lerp(grab, drop, Ease.InOutQuad(k)));
                for (int i = 0; i < moving.Count; i++)
                {
                    float ki = Mathf.Clamp01(k * 1.25f - i * 0.25f / Mathf.Max(1, moving.Count));
                    var p = Vector3.Lerp(from[i], to[i], Ease.InOutQuad(ki));
                    p.y += Mathf.Sin(ki * Mathf.PI) * 0.06f;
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
            props.localPosition = propsBase + Vector3.up * (Mathf.Abs(Mathf.Sin(Time.time * 55f)) * 0.012f * jolt);
        }
    }
}
