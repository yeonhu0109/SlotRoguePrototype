using System;
using System.Collections.Generic;
using System.IO;
using SlotRogue.Core;
using SlotRogue.Game;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SlotRogue.EditorTools
{
    /// <summary>
    /// Slot 모듈 프리팹 생성기 (에디터 전용, 한 번 실행 → 프리팹이 원본).
    ///   Prefabs/Slot/SlotMachine.prefab — 3D 슬롯 머신 그레이박스 + 릴·램프·레버 (루트: SlotCabinet + SlotModule)
    ///   Prefabs/Slot/SlotPanel.prefab   — 스핀/리롤/정산 버튼 + 정산 미리보기 (루트: SlotPanel)
    ///   Prefabs/Slot/SlotFxText.prefab  — "꽝"/"JACKPOT!" 글자 연출
    /// 치수는 프로토타입 SlotCabinet/SlotReel과 같다 (루트 로컬 좌표, 루트 배율 1.3, 정면 = -z).
    /// 램프 헤일로는 SlotSpot(-1.6,0,0.5, rotY -20)에 놓였을 때 좌석 카메라(0,2.3,-3.6)를 보도록 구워 둔다.
    /// </summary>
    public static class SlotPrefabBuilder
    {
        public const string PrefabDir = "Assets/_Project/Prefabs/Slot";
        public const string MachinePath = PrefabDir + "/SlotMachine.prefab";
        public const string PanelPath = PrefabDir + "/SlotPanel.prefab";
        public const string FxTextPath = PrefabDir + "/SlotFxText.prefab";

        // 배치 기준 (Casino 씬의 SlotSpot / SeatPose와 같아야 헤일로 방향이 맞는다)
        static readonly Vector3 SpotPosition = new Vector3(-1.6f, 0f, 0.5f);
        static readonly Quaternion SpotRotation = Quaternion.Euler(0f, -20f, 0f);
        static readonly Vector3 SeatCamera = new Vector3(0f, 2.3f, -3.6f);

        // 캐비닛 치수 (프로토타입 SlotCabinet)
        const float Scale = 1.3f;
        const float HousingTilt = 14f;
        static readonly Vector3 HousingPos = new Vector3(0f, 0.86f, -0.17f);
        const float OpeningHalfW = 0.63f, OpeningHalfH = 0.4f, FrontZ = -0.16f;
        const float ReelSpacing = 0.42f;
        const float AxisZ = -0.13f + SlotReel.Radius; // 가운데 행 면이 z=-0.13에 오도록
        static readonly Vector3 CardExitLocal = new Vector3(0f, 0.36f, -0.45f);
        static readonly Vector3 SignPos = new Vector3(0f, 1.4f, -0.03f);
        const float StileW = 0.15f, BarH = 0.075f;

        [MenuItem("SlotRogue/Slot/Build Prefabs")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(PrefabDir);
            var fx = BuildFxText();
            BuildPanel();
            BuildMachine(fx);
            AssetDatabase.SaveAssets();
        }

        static Material M(string name) => AssetDatabase.LoadAssetAtPath<Material>(SlotArtBaker.Mat(name));
        static Sprite S(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(SlotArtBaker.Tex(name));

        static GameObject Save(GameObject root, string path)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path, out bool ok);
            Object.DestroyImmediate(root);
            if (!ok) throw new InvalidOperationException($"프리팹 저장 실패: {path}");
            return prefab;
        }

        static void Set(Object target, string field, Object value) => ProjectSetup.Set(target, field, value);

        static void SetArray(Object target, string field, IList<Object> values)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null) throw new ArgumentException($"{target.GetType().Name}.{field} 없음");
            prop.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetValue(Object target, string field, Action<SerializedProperty> set)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null) throw new ArgumentException($"{target.GetType().Name}.{field} 없음");
            set(prop);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ═════════════════════ 3D 슬롯 머신 ═════════════════════

        static GameObject BuildMachine(GameObject fxPrefab)
        {
            var root = new GameObject("SlotMachine");
            // 헤일로를 좌석 카메라 쪽으로 굽기 위해 실제 배치 자리에서 만든 뒤, 저장 전에 위치·회전만 0으로 돌린다
            root.transform.SetPositionAndRotation(SpotPosition, SpotRotation);
            root.transform.localScale = Vector3.one * Scale;
            var cabinet = root.AddComponent<SlotCabinet>();
            var module = root.AddComponent<SlotModule>();
            var r = root.transform;

            var body = M("SlotBody");
            var bodyDark = M("SlotBodyDark");
            var frame = M("SlotFrame");
            var brass = M("SlotBrass");
            var interior = M("SlotInterior");

            // ── Visual: 정적 그레이박스 ──
            var visual = Group(r, "Visual", Vector3.zero, Quaternion.identity);
            BuildBody(visual, body, bodyDark, brass);
            BuildHousingFrame(visual, body, frame, brass, interior);
            var signVisual = Group(visual, "SignBox", SignPos, Quaternion.identity);
            Box(signVisual, "SignBox", Vector3.zero, new Vector3(1.58f, 0.22f, 0.14f), bodyDark);
            Box(signVisual, "SignTrimTop", new Vector3(0f, 0.11f, -0.07f), new Vector3(1.6f, 0.016f, 0.02f), brass);
            Box(signVisual, "SignTrimBottom", new Vector3(0f, -0.11f, -0.07f), new Vector3(1.6f, 0.016f, 0.02f), brass);
            float[] gaugeX = { -0.66f, -0.53f, 0.53f, 0.66f };
            foreach (var gx in gaugeX)
                Prim(PrimitiveType.Cylinder, signVisual, "GaugeSocket", new Vector3(gx, -0.005f, -0.072f), new Vector3(0.085f, 0.006f, 0.085f), brass, new Vector3(90f, 0f, 0f));
            var c = CardExitLocal;
            Box(visual, "DispenserPlate", new Vector3(c.x, c.y, -0.428f), new Vector3(0.5f, 0.1f, 0.016f), brass);
            Box(visual, "DispenserSlot", new Vector3(c.x, c.y, -0.437f), new Vector3(0.4f, 0.034f, 0.01f), M("SlotHole"));
            Box(visual, "DispenserLip", new Vector3(c.x, c.y - 0.045f, -0.45f), new Vector3(0.46f, 0.012f, 0.045f), brass);
            Box(visual, "LeverMount", new Vector3(0.855f, 0.62f, 0.06f), new Vector3(0.08f, 0.24f, 0.22f), frame);
            Prim(PrimitiveType.Cylinder, visual, "LeverHub", new Vector3(0.9f, 0.62f, 0.06f), new Vector3(0.1f, 0.025f, 0.1f), brass, new Vector3(0f, 0f, 90f));

            // ── ReelWindow: 릴·당첨 라인·행 램프·창 번쩍임 ──
            var window = Group(r, "ReelWindow", HousingPos, Quaternion.Euler(HousingTilt, 0f, 0f));
            var reels = new Object[SlotMachine.Reels];
            for (int reel = 0; reel < SlotMachine.Reels; reel++)
                reels[reel] = BuildReel(window, reel);
            var winLines = new Object[SlotMachine.Rows];
            for (int row = 0; row < SlotMachine.Rows; row++)
            {
                float a = SlotReel.RowAngles[row] * Mathf.Deg2Rad;
                float rad = SlotReel.Radius + 0.05f;
                var pos = new Vector3(0f, Mathf.Sin(a) * rad, AxisZ - Mathf.Cos(a) * rad);
                var line = Quad(window, $"WinLine_{row}", pos, new Vector2(OpeningHalfW * 2f, 0.05f), M("SlotLine"), new Vector3(SlotReel.RowAngles[row], 0f, 0f));
                line.enabled = false;
                winLines[row] = line;
            }
            var flash = Quad(window, "WindowFlash", new Vector3(0f, 0f, FrontZ - 0.01f), new Vector2(OpeningHalfW * 3.2f, OpeningHalfH * 3.4f), M("SlotFlash"));
            flash.enabled = false;
            var rowLamps = new Object[SlotMachine.Rows * 2];
            for (int row = 0; row < SlotMachine.Rows; row++)
            {
                float y = Mathf.Sin(SlotReel.RowAngles[row] * Mathf.Deg2Rad) * SlotReel.Radius * 0.97f;
                for (int side = 0; side < 2; side++)
                {
                    float x = (side == 0 ? -1f : 1f) * (OpeningHalfW + StileW * 0.5f);
                    rowLamps[row * 2 + side] = Lamp(window, $"RowLamp_{row}_{side}", new Vector3(x, y, FrontZ - 0.02f), 0.05f,
                        new Color(0.22f, 0.08f, 0.06f), 5.5f, 0.85f);
                }
            }

            // ── Sign: 표지판 글자면·잭팟 게이지·체이스 전구 ──
            var sign = Group(r, "Sign", SignPos, Quaternion.identity);
            var signFace = Quad(sign, "SignFace", new Vector3(0f, -0.005f, -0.073f), new Vector2(0.88f, 0.196f), M("SlotSign"));
            var gauge = new Object[Battle.JackpotMax];
            for (int i = 0; i < gauge.Length && i < gaugeX.Length; i++)
                gauge[i] = Lamp(sign, $"GaugeLamp_{i}", new Vector3(gaugeX[i], -0.005f, -0.085f), 0.065f, new Color(0.16f, 0.07f, 0.04f), 4.5f, 0.75f);
            const int chaseCount = 17;
            var chase = new Object[chaseCount];
            for (int i = 0; i < chaseCount; i++)
            {
                float x = Mathf.Lerp(-0.76f, 0.76f, i / (float)(chaseCount - 1));
                chase[i] = Lamp(sign, $"Chase_{i}", new Vector3(x, 0.118f, -0.06f), 0.03f, new Color(0.25f, 0.16f, 0.08f), 4f, 0.55f);
            }

            // ── 배출구 ──
            var cardExit = Group(r, "CardExit", CardExitLocal, Quaternion.identity);
            var dispenser = Group(r, "Dispenser", Vector3.zero, Quaternion.identity);
            var dispenserGlow = Quad(dispenser, "DispenserGlow", new Vector3(c.x, c.y, -0.443f), new Vector2(0.38f, 0.022f), M("SlotUnlit"));
            var dispenserHalo = Billboard(dispenser, "DispenserHalo", new Vector3(c.x, c.y, -0.443f), 0.5f, M("SlotLampGlow"), 0.05f);
            dispenserHalo.transform.localScale = new Vector3(0.62f, 0.2f, 1f);
            dispenserHalo.enabled = false;

            // ── 레버 (클릭 = 스핀) ──
            const float len = 0.5f;
            var lever = Group(r, "Lever", new Vector3(0.93f, 0.62f, 0.06f), Quaternion.identity);
            Prim(PrimitiveType.Cylinder, lever, "LeverRod", new Vector3(0f, len * 0.5f, 0f), new Vector3(0.045f, len * 0.5f, 0.045f), M("SlotChrome"));
            var ball = Prim(PrimitiveType.Sphere, lever, "LeverBall", new Vector3(0f, len + 0.04f, 0f), Vector3.one * 0.14f, M("SlotLeverBall")).GetComponent<Renderer>();
            var leverBox = lever.gameObject.AddComponent<BoxCollider>();
            leverBox.center = new Vector3(0f, len * 0.6f, 0f);
            leverBox.size = new Vector3(0.2f, len + 0.2f, 0.2f);

            // ── 조명 ──
            var signLight = PointLight(r, "SignLight", new Vector3(0f, 1.42f, -0.5f), new Color(1f, 0.42f, 0.25f), 0.9f, 1.3f);
            var windowLight = PointLight(r, "WindowLight", new Vector3(0f, 0.8f, -0.75f), new Color(1f, 0.78f, 0.5f), 0.5f, 1.4f);

            // ── 글자 연출 위치 / 몸체 충돌 ──
            var fxWindow = Group(r, "FxWindow", new Vector3(0f, 0.86f, -0.45f), Quaternion.identity);
            var fxSign = Group(r, "FxSign", new Vector3(0f, 1.4f, -0.2f), Quaternion.identity);
            var collision = Group(r, "Collision", Vector3.zero, Quaternion.identity);
            var box = collision.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.76f, -0.02f);
            box.size = new Vector3(1.66f, 1.52f, 0.9f);

            // ── 참조 연결 ──
            SetArray(cabinet, "reels", reels);
            SetArray(cabinet, "rowLamps", rowLamps);
            SetArray(cabinet, "winLines", winLines);
            Set(cabinet, "windowFlash", flash);
            Set(cabinet, "windowLight", windowLight);
            SetArray(cabinet, "chaseLamps", chase);
            SetArray(cabinet, "gaugeLamps", gauge);
            Set(cabinet, "signFace", signFace);
            Set(cabinet, "signLight", signLight);
            Set(cabinet, "cardExit", cardExit);
            Set(cabinet, "dispenserGlow", dispenserGlow);
            Set(cabinet, "dispenserHalo", dispenserHalo);
            Set(cabinet, "lever", lever);
            Set(cabinet, "leverCollider", leverBox);
            Set(cabinet, "leverBall", ball);
            Set(cabinet, "fxWindow", fxWindow);
            Set(cabinet, "fxSign", fxSign);
            SetValue(module, "order", p => p.intValue = 10);
            Set(module, "cabinet", cabinet);
            Set(module, "fxTextPrefab", fxPrefab.GetComponent<SlotFxText>());

            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            return Save(root, MachinePath);
        }

        static void BuildBody(Transform v, Material body, Material bodyDark, Material brass)
        {
            Box(v, "Plinth", new Vector3(0f, 0.03f, -0.02f), new Vector3(1.7f, 0.06f, 0.9f), bodyDark);
            Box(v, "Body", new Vector3(0f, 0.68f, 0.18f), new Vector3(1.62f, 1.36f, 0.5f), body);
            Box(v, "Console", new Vector3(0f, 0.25f, -0.24f), new Vector3(1.62f, 0.38f, 0.36f), body);
            // 콘솔 앞면 장식: 어두운 패널 + 놋쇠 띠
            Box(v, "ConsolePanel", new Vector3(0f, 0.27f, -0.425f), new Vector3(1.4f, 0.26f, 0.012f), bodyDark);
            Box(v, "ConsoleTrimTop", new Vector3(0f, 0.43f, -0.425f), new Vector3(1.64f, 0.022f, 0.03f), brass);
            Box(v, "ConsoleTrimLow", new Vector3(0f, 0.08f, -0.425f), new Vector3(1.64f, 0.02f, 0.03f), brass);
            // 몸체 세로 모서리 놋쇠
            for (int s = -1; s <= 1; s += 2)
            {
                Box(v, "EdgeTrim", new Vector3(s * 0.815f, 0.68f, -0.07f), new Vector3(0.02f, 1.3f, 0.02f), brass);
                Box(v, "ConsoleEdge", new Vector3(s * 0.815f, 0.25f, -0.42f), new Vector3(0.022f, 0.38f, 0.022f), brass);
            }
        }

        static void BuildHousingFrame(Transform v, Material shell, Material frame, Material brass, Material interior)
        {
            var h = Group(v, "ReelHousing", HousingPos, Quaternion.Euler(HousingTilt, 0f, 0f));

            // 프레임: 깊은 상자로 만들어 창 밖으로 벗어난 릴 면을 가린다
            const float depth = 0.76f, zc = FrontZ + depth * 0.5f;
            float outerW = (OpeningHalfW + StileW) * 2f;
            Box(h, "FrameTop", new Vector3(0f, OpeningHalfH + BarH * 0.5f, zc), new Vector3(outerW, BarH, depth), shell);
            Box(h, "FrameBottom", new Vector3(0f, -OpeningHalfH - BarH * 0.5f, zc), new Vector3(outerW, BarH, depth), shell);
            for (int s = -1; s <= 1; s += 2)
                Box(h, "Stile", new Vector3(s * (OpeningHalfW + StileW * 0.5f), 0f, zc), new Vector3(StileW, OpeningHalfH * 2f, depth), shell);
            Box(h, "Backplate", new Vector3(0f, 0f, FrontZ + depth - 0.01f), new Vector3(OpeningHalfW * 2f, OpeningHalfH * 2f, 0.02f), interior);

            // 창 테두리 놋쇠
            float tz = FrontZ - 0.008f;
            Box(h, "TrimTop", new Vector3(0f, OpeningHalfH + 0.012f, tz), new Vector3(OpeningHalfW * 2f + 0.05f, 0.024f, 0.02f), brass);
            Box(h, "TrimBottom", new Vector3(0f, -OpeningHalfH - 0.012f, tz), new Vector3(OpeningHalfW * 2f + 0.05f, 0.024f, 0.02f), brass);
            for (int s = -1; s <= 1; s += 2)
                Box(h, "TrimSide", new Vector3(s * (OpeningHalfW + 0.012f), 0f, tz), new Vector3(0.024f, OpeningHalfH * 2f + 0.05f, 0.02f), brass);
            // 하우징 바깥 테두리 놋쇠
            float ow = OpeningHalfW + StileW, oh = OpeningHalfH + BarH;
            Box(h, "OuterTop", new Vector3(0f, oh, FrontZ), new Vector3(ow * 2f + 0.02f, 0.018f, 0.03f), brass);
            Box(h, "OuterBottom", new Vector3(0f, -oh, FrontZ), new Vector3(ow * 2f + 0.02f, 0.018f, 0.03f), brass);
            for (int s = -1; s <= 1; s += 2)
                Box(h, "OuterSide", new Vector3(s * ow, 0f, FrontZ), new Vector3(0.018f, oh * 2f, 0.03f), brass);

            // 릴 사이 칸막이
            for (int s = -1; s <= 1; s += 2)
                Box(h, "Divider", new Vector3(s * ReelSpacing * 0.5f, 0f, FrontZ + 0.2f), new Vector3(0.04f, OpeningHalfH * 2f, 0.4f), frame);
            for (int s = -1; s <= 1; s += 2)
                Box(h, "DividerTrim", new Vector3(s * ReelSpacing * 0.5f, 0f, FrontZ - 0.004f), new Vector3(0.012f, OpeningHalfH * 2f, 0.01f), brass);

            // 유리
            Quad(h, "Glass", new Vector3(0f, 0f, FrontZ + 0.002f), new Vector2(OpeningHalfW * 2f, OpeningHalfH * 2f), M("SlotGlass"));

            // 행 램프 소켓 (좌우 기둥)
            for (int row = 0; row < SlotMachine.Rows; row++)
            {
                float y = Mathf.Sin(SlotReel.RowAngles[row] * Mathf.Deg2Rad) * SlotReel.Radius * 0.97f;
                for (int side = 0; side < 2; side++)
                {
                    float x = (side == 0 ? -1f : 1f) * (OpeningHalfW + StileW * 0.5f);
                    Prim(PrimitiveType.Cylinder, h, "LampSocket", new Vector3(x, y, FrontZ - 0.004f), new Vector3(0.07f, 0.006f, 0.07f), brass, new Vector3(90f, 0f, 0f));
                }
            }
        }

        /// <summary>릴 하나 (Reel{n}): 띠 + Spinner(면 12개) + 행별 하이라이트.</summary>
        static SlotReel BuildReel(Transform window, int index)
        {
            var t = Group(window, $"Reel{index}", new Vector3((index - 1) * ReelSpacing, 0f, AxisZ), Quaternion.identity);
            var reel = t.gameObject.AddComponent<SlotReel>();

            var bandGo = new GameObject("Band", typeof(MeshFilter), typeof(MeshRenderer));
            bandGo.transform.SetParent(t, false);
            bandGo.GetComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(SlotArtBaker.BandMeshPath);
            var band = bandGo.GetComponent<MeshRenderer>();
            band.sharedMaterial = M("SlotBand");
            NoShadows(band);

            var spinner = Group(t, "Spinner", Vector3.zero, Quaternion.identity);
            var symbols = (SymbolType[])Enum.GetValues(typeof(SymbolType));
            var faces = new Object[SlotReel.FaceCount];
            float r = SlotReel.Radius + 0.004f;
            for (int i = 0; i < SlotReel.FaceCount; i++)
            {
                float a = i * SlotReel.Pitch;
                var face = new GameObject($"Face_{i}", typeof(SpriteRenderer));
                face.transform.SetParent(spinner, false);
                face.transform.localPosition = new Vector3(0f, Mathf.Sin(a * Mathf.Deg2Rad) * r, -Mathf.Cos(a * Mathf.Deg2Rad) * r);
                face.transform.localRotation = Quaternion.Euler(a, 0f, 0f);
                var sr = face.GetComponent<SpriteRenderer>();
                sr.sharedMaterial = M("SlotSymbol");
                NoShadows(sr);
                // 편집 화면용 기본 아이콘 (Play 중에는 VisualCatalog 아이콘으로 바뀐다)
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SymbolIconBaker.PathFor(symbols[(i * 3 + index * 5) % symbols.Length]));
                sr.sprite = sprite;
                float longest = sprite != null ? Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y) : 1f;
                face.transform.localScale = Vector3.one * (SlotReel.FaceSize / longest);
                sr.enabled = Mathf.Abs(Mathf.DeltaAngle(0f, a)) <= 62f;
                faces[i] = sr;
            }

            var frames = new Object[3];
            var glows = new Object[3];
            float fr = SlotReel.Radius + 0.03f;
            for (int row = 0; row < 3; row++)
            {
                float a = SlotReel.RowAngles[row];
                var pos = new Vector3(0f, Mathf.Sin(a * Mathf.Deg2Rad) * fr, -Mathf.Cos(a * Mathf.Deg2Rad) * fr);
                var glow = Quad(t, $"CellGlow_{row}", pos, new Vector2(0.46f, 0.4f), M("SlotCellGlow"), new Vector3(a, 0f, 0f));
                var frame = Quad(t, $"CellFrame_{row}", pos, SlotReel.FrameSize, M("SlotCellFrame"), new Vector3(a, 0f, 0f));
                glow.enabled = frame.enabled = false;
                glows[row] = glow;
                frames[row] = frame;
            }

            Set(reel, "spinner", spinner);
            Set(reel, "band", band);
            SetArray(reel, "faces", faces);
            SetArray(reel, "frames", frames);
            SetArray(reel, "glows", glows);
            SetValue(reel, "seed", p => p.intValue = 7919 * (index + 1));
            return reel;
        }

        /// <summary>전구: SlotLamp(빈 오브젝트) + Bulb(Unlit 구) + Halo(카메라를 향한 SoftGlow 쿼드).</summary>
        static SlotLamp Lamp(Transform parent, string name, Vector3 localPos, float size, Color offColor, float haloScale, float haloAlpha)
        {
            var t = Group(parent, name, localPos, Quaternion.identity);
            var lamp = t.gameObject.AddComponent<SlotLamp>();
            var bulb = Prim(PrimitiveType.Sphere, t, "Bulb", Vector3.zero, Vector3.one * size, M("SlotUnlit")).GetComponent<Renderer>();
            NoShadows(bulb);
            var halo = Billboard(t, "Halo", Vector3.zero, size * haloScale, M("SlotLampGlow"), size * 1.5f);
            halo.enabled = false;
            Set(lamp, "bulb", bulb);
            Set(lamp, "halo", halo);
            SetValue(lamp, "offColor", p => p.colorValue = offColor);
            SetValue(lamp, "haloAlpha", p => p.floatValue = haloAlpha);
            return lamp;
        }

        static Light PointLight(Transform parent, string name, Vector3 pos, Color color, float intensity, float range)
        {
            var t = Group(parent, name, pos, Quaternion.identity);
            var l = t.gameObject.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range * Scale; // 조명 범위는 Transform 배율을 따르지 않는다
            l.shadows = LightShadows.None;
            return l;
        }

        // ───────────── 도형 헬퍼 ─────────────

        static Transform Group(Transform parent, string name, Vector3 localPos, Quaternion localRot)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            t.localRotation = localRot;
            return t;
        }

        static GameObject Prim(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 scale, Material material, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(euler);
            t.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        static Renderer Box(Transform parent, string name, Vector3 pos, Vector3 size, Material material) =>
            Prim(PrimitiveType.Cube, parent, name, pos, size, material).GetComponent<Renderer>();

        /// <summary>Unlit 쿼드 (앞면 = -z, 카메라 쪽). 그림자 없음.</summary>
        static Renderer Quad(Transform parent, string name, Vector3 pos, Vector2 size, Material material, Vector3 euler = default)
        {
            var r = Prim(PrimitiveType.Quad, parent, name, pos, new Vector3(size.x, size.y, 1f), material, euler).GetComponent<Renderer>();
            NoShadows(r);
            return r;
        }

        /// <summary>좌석 카메라를 정면으로 바라보는 쿼드 (발광 헤일로). 표면에 잘리지 않도록 카메라 쪽으로 pull만큼 당긴다.</summary>
        static Renderer Billboard(Transform parent, string name, Vector3 localPos, float size, Material material, float pull)
        {
            var r = Quad(parent, name, localPos, new Vector2(size, size), material);
            var t = r.transform;
            Vector3 toCam = (SeatCamera - t.position).normalized;
            t.position += toCam * pull;
            t.rotation = Quaternion.LookRotation(-toCam, Vector3.up);
            return r;
        }

        static void NoShadows(Renderer r)
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        // ═════════════════════ UI ═════════════════════

        static readonly Color PanelBg = new Color(0.045f, 0.03f, 0.035f, 0.82f);
        static readonly Color PreviewBg = new Color(0.045f, 0.03f, 0.035f, 0.86f);
        static readonly Color PanelOutline = new Color(0.45f, 0.33f, 0.16f, 0.9f);
        static readonly Color TitleColor = new Color(0.85f, 0.65f, 0.28f);
        static readonly Color OverflowRed = new Color(0.95f, 0.35f, 0.3f);

        static GameObject BuildPanel()
        {
            var root = UiRect(null, "SlotPanel");
            Stretch(root);
            var panel = root.gameObject.AddComponent<SlotPanel>();

            // ── 버튼 패널 (화면 우측 x 1560~1900, y 320~760) ──
            var controls = UiRect(root, "Controls");
            Place(controls, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 320f), new Vector2(340f, 440f));
            PanelImage(controls, PanelBg);
            var title = Text(controls, "Title", "SLOT", 22, TitleColor, bold: true);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(300f, 28f));
            var status = Text(controls, "Status", "스핀해서 카드를 뽑으세요", 20, Theme.TextDim);
            Place(status.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(320f, 28f));

            var entries = new[]
            {
                Button(controls, "Spin", "스핀", "Space", -76f, 112f, new Color(0.5f, 0.07f, 0.08f)),
                Button(controls, "Reroll", "리롤", $"칩 {Battle.RerollChipCost}  ·  R", -204f, 94f, new Color(0.17f, 0.15f, 0.2f)),
                Button(controls, "Collect", "정산", "Space", -314f, 112f, new Color(0.06f, 0.26f, 0.19f)),
            };

            // ── 정산 미리보기 (버튼 패널 바로 아래 y 150~312) ──
            var preview = BuildRewardPreview(root);

            Set(panel, "controls", controls);
            Set(panel, "status", status);
            Set(panel, "rewardPreview", preview);
            var so = new SerializedObject(panel);
            var arr = so.FindProperty("entries");
            arr.arraySize = entries.Length;
            for (int i = 0; i < entries.Length; i++)
            {
                var e = arr.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("Button").objectReferenceValue = entries[i].Button;
                e.FindPropertyRelative("Glow").objectReferenceValue = entries[i].Glow;
                e.FindPropertyRelative("Outline").objectReferenceValue = entries[i].Outline;
                e.FindPropertyRelative("Label").objectReferenceValue = entries[i].Label;
                e.FindPropertyRelative("Sub").objectReferenceValue = entries[i].Sub;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return Save(root.gameObject, PanelPath);
        }

        static SlotPanel.Entry Button(RectTransform parent, string name, string label, string sub, float y, float height, Color color)
        {
            var e = new SlotPanel.Entry();
            var glow = Image(parent, name + "Glow", new Color(1f, 0.78f, 0.3f, 0f), S("SoftGlow"), sliced: false);
            Place(glow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, y - height * 0.5f), new Vector2(340f, height + 70f));
            glow.raycastTarget = false;
            e.Glow = glow;

            var bg = Image(parent, name, color, S("RoundedRect"), sliced: true);
            bg.raycastTarget = true;
            Place(bg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, y - height * 0.5f), new Vector2(300f, height));
            var button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.25f, 1.15f, 1f);
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.8f, 0.75f, 0.7f);
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.7f);
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            e.Button = button;
            e.Outline = Outline(bg.gameObject, Theme.PanelBorder, 2f);

            e.Label = Text(bg.rectTransform, "Label", label, 38, Theme.Text, bold: true);
            var lr = e.Label.rectTransform;
            Stretch(lr);
            lr.offsetMin = new Vector2(0f, height * 0.3f);
            lr.offsetMax = new Vector2(0f, -4f);

            e.Sub = Text(bg.rectTransform, "Sub", sub, 19, Theme.TextDim);
            var sr = e.Sub.rectTransform;
            sr.anchorMin = new Vector2(0f, 0f);
            sr.anchorMax = new Vector2(1f, 0f);
            sr.pivot = new Vector2(0.5f, 0f);
            sr.anchoredPosition = new Vector2(0f, 8f);
            sr.sizeDelta = new Vector2(0f, height * 0.32f);
            return e;
        }

        static SlotRewardPreview BuildRewardPreview(RectTransform parent)
        {
            var root = UiRect(parent, "RewardPreview");
            Place(root, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 150f), new Vector2(340f, 162f));
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            var preview = root.gameObject.AddComponent<SlotRewardPreview>();
            PanelImage(root, PreviewBg);

            var title = Text(root, "Title", "정산하면 받는 카드", 18, TitleColor, bold: true);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(320f, 24f));
            var miss = Text(root, "Miss", "", 20, Theme.TextDim);
            Place(miss.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(320f, 90f));

            const int n = SlotRewardPreview.MaxCards;
            const float w = SlotRewardPreview.CardW, gap = SlotRewardPreview.CardGap;
            float totalW = n * w + (n - 1) * gap;
            var so = new SerializedObject(preview);
            var cards = so.FindProperty("cards");
            cards.arraySize = n;
            for (int i = 0; i < n; i++)
            {
                float x = -totalW * 0.5f + w * 0.5f + i * (w + gap);
                var bg = Image(root, "Card" + i, new Color(0.11f, 0.08f, 0.08f), S("RoundedRect"), sliced: true);
                var rect = bg.rectTransform;
                Place(rect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, SlotRewardPreview.CardY), new Vector2(w, SlotRewardPreview.CardH));
                var cardGroup = bg.gameObject.AddComponent<CanvasGroup>();
                var border = Outline(bg.gameObject, Theme.Gold, 2.5f);

                var icon = Image(rect, "Icon", Color.white, AssetDatabase.LoadAssetAtPath<Sprite>(SymbolIconBaker.PathFor(SymbolType.Revolver)), sliced: false);
                icon.preserveAspect = true;
                Place(icon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(40f, 40f));

                var name = Text(rect, "Name", "리볼버", 15, Theme.Text, bold: true);
                Place(name.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -45f), new Vector2(w - 6f, 20f));

                var desc = Text(rect, "Desc", "AP 1 · 피해 6", 12, Theme.TextDim, align: TextAlignmentOptions.Top, wrap: true);
                Place(desc.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(w - 8f, 36f));

                var overflow = UiRect(rect, "Overflow");
                Stretch(overflow);
                ShadowedText(overflow, "손패 가득\n→ 칩 +1", 15, OverflowRed, 2f);
                overflow.gameObject.SetActive(false);

                var e = cards.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("Rect").objectReferenceValue = rect;
                e.FindPropertyRelative("Group").objectReferenceValue = cardGroup;
                e.FindPropertyRelative("Bg").objectReferenceValue = bg;
                e.FindPropertyRelative("Icon").objectReferenceValue = icon;
                e.FindPropertyRelative("Border").objectReferenceValue = border;
                e.FindPropertyRelative("Name").objectReferenceValue = name;
                e.FindPropertyRelative("Desc").objectReferenceValue = desc;
                e.FindPropertyRelative("Overflow").objectReferenceValue = overflow.gameObject;
            }

            var footer = Text(root, "Footer", "", 16, Theme.Text);
            Place(footer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 3f), new Vector2(330f, 22f));

            so.FindProperty("group").objectReferenceValue = group;
            so.FindProperty("title").objectReferenceValue = title;
            so.FindProperty("missText").objectReferenceValue = miss;
            so.FindProperty("footer").objectReferenceValue = footer;
            so.ApplyModifiedPropertiesWithoutUndo();

            root.gameObject.SetActive(false); // 스핀 결과가 나올 때 SlotModule이 켠다
            return preview;
        }

        static GameObject BuildFxText()
        {
            var root = UiRect(null, "SlotFxText");
            Place(root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(804f, 162f));
            var fx = root.gameObject.AddComponent<SlotFxText>();
            var (text, shadow) = ShadowedText(root, "꽝", 108, new Color(0.85f, 0.12f, 0.12f), 6f);
            Set(fx, "text", text);
            Set(fx, "shadow", shadow);
            return Save(root.gameObject, FxTextPath);
        }

        // ───────────── UI 헬퍼 ─────────────

        static RectTransform UiRect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            var rt = (RectTransform)go.transform;
            if (parent != null) rt.SetParent(parent, false);
            return rt;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }

        static Image Image(Transform parent, string name, Color color, Sprite sprite, bool sliced)
        {
            var rt = UiRect(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.type = sliced ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>패널 배경 (모서리 깎인 사각형 + 놋쇠 테두리), 부모 전체 크기.</summary>
        static void PanelImage(RectTransform parent, Color color)
        {
            var bg = Image(parent, "Panel", color, S("RoundedRect"), sliced: true);
            Stretch(bg.rectTransform);
            Outline(bg.gameObject, PanelOutline, 2f);
        }

        static Outline Outline(GameObject go, Color color, float distance)
        {
            var o = go.AddComponent<Outline>();
            o.effectColor = color;
            o.effectDistance = new Vector2(distance, -distance);
            return o;
        }

        static TextMeshProUGUI Text(Transform parent, string name, string content, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Center, bool bold = false, bool wrap = false)
        {
            var rt = UiRect(parent, name);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (TMP_Settings.defaultFontAsset != null) t.font = TMP_Settings.defaultFontAsset;
            t.text = content;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            t.richText = true;
            t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>검은 그림자 글자 + 본문 글자 (부모 전체 크기). 픽셀 비트맵 폰트는 TMP 외곽선을 못 쓴다.</summary>
        static (TextMeshProUGUI text, TextMeshProUGUI shadow) ShadowedText(RectTransform parent, string content, float size, Color color, float offset)
        {
            var shadow = Text(parent, "Shadow", content, size, new Color(0f, 0f, 0f, 0.85f), bold: true);
            Stretch(shadow.rectTransform);
            shadow.rectTransform.offsetMin = new Vector2(offset, -offset);
            shadow.rectTransform.offsetMax = new Vector2(offset, -offset);
            var text = Text(parent, "Text", content, size, color, bold: true);
            Stretch(text.rectTransform);
            return (text, shadow);
        }
    }
}
