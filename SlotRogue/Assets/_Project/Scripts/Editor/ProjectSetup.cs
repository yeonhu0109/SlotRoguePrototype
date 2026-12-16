using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SlotRogue.Core;
using SlotRogue.Game;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using Stage = SlotRogue.Game.Stage;

namespace SlotRogue.EditorTools
{
    /// <summary>
    /// 프로젝트 설정 도구. 메뉴 SlotRogue/Setup/... 또는 배치모드 -executeMethod SlotRogue.EditorTools.ProjectSetup.SetupAll.
    /// 모든 단계는 여러 번 실행해도 안전하다 (이미 있는 에셋은 건드리지 않음, 외부 에셋 분할은 매번 다시 맞춤).
    /// Casino 씬은 없을 때만 만든다 — 만든 뒤에는 씬 파일이 원본이다.
    /// </summary>
    public static class ProjectSetup
    {
        public const string Root = "Assets/_Project";
        const string SettingsDir = Root + "/Settings";
        const string UrpPath = SettingsDir + "/URP_Pipeline.asset";
        const string RendererPath = SettingsDir + "/URP_Renderer.asset";
        public const string WorldTexturePath = SettingsDir + "/WorldView.renderTexture";
        const string FontPath = Root + "/Fonts/Galmuri11.ttf";
        const string FontAssetPath = Root + "/Fonts/Galmuri11 Pixel.asset";
        public const string CatalogPath = Root + "/Data/VisualCatalog.asset";
        public const string InputPath = Root + "/Input/SlotRogue.inputactions";
        public const string CasinoScenePath = Root + "/Scenes/Casino.unity";
        const string ThirdParty = Root + "/ThirdParty";
        const string TmpEssentials = "Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage";

        public const int RenderWidth = 320, RenderHeight = 180;

        /// <summary>
        /// 1단계 (새 프로젝트에서 처음 한 번): URP 지정 + TMP Essential Resources 임포트.
        /// 패키지 임포트는 비동기라 같은 실행 안에서 폰트를 만들 수 없다 → 끝난 뒤 <see cref="SetupAll"/>.
        /// </summary>
        [MenuItem("SlotRogue/Setup/Bootstrap (URP + TMP)")]
        public static void Bootstrap()
        {
            EnsureUrp();
            EnsureTmpEssentials();
            AssetDatabase.SaveAssets();
        }

        [MenuItem("SlotRogue/Setup/All")]
        public static void SetupAll()
        {
            EnsureUrp();
            EnsureTmpEssentials();
            EnsureFontAsset();
            EnsureWorldTexture();
            SymbolIconBaker.BakeAll();
            SliceThirdParty();
            EnsureCatalog();
            EnsureCasinoScene();
            AssetDatabase.SaveAssets();
            Debug.Log("[ProjectSetup] 완료");
        }

        // ───────────── URP ─────────────

        [MenuItem("SlotRogue/Setup/URP")]
        public static void EnsureUrp()
        {
            Directory.CreateDirectory(SettingsDir);
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpPath);
            if (urp == null)
            {
                var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, RendererPath);
                urp = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(urp, UrpPath);
            }
            urp.msaaSampleCount = 1;  // 픽셀 렌더: 안티앨리어싱 없음
            urp.renderScale = 1f;
            urp.supportsHDR = false;
            urp.shadowDistance = 25f;
            var so = new SerializedObject(urp);
            so.FindProperty("m_AdditionalLightShadowsSupported").boolValue = true; // 테이블 스포트라이트 그림자
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);

            GraphicsSettings.defaultRenderPipeline = urp;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
            }
            QualitySettings.SetQualityLevel(current, false);
        }

        // ───────────── TextMeshPro + 픽셀 폰트 ─────────────

        public static void EnsureTmpEssentials()
        {
            if (AssetDatabase.IsValidFolder("Assets/TextMesh Pro")) return;
            AssetDatabase.ImportPackage(TmpEssentials, false);
            AssetDatabase.Refresh();
        }

        /// <summary>Galmuri11 → TMP 폰트 에셋 (힌팅 래스터 11pt, 동적, Point 필터) + TMP 기본 폰트로 지정.</summary>
        [MenuItem("SlotRogue/Setup/Pixel Font")]
        public static void EnsureFontAsset()
        {
            if (!AssetDatabase.IsValidFolder("Assets/TextMesh Pro"))
            {
                Debug.LogWarning("[ProjectSetup] TMP Essential Resources가 아직 없음 — 임포트가 끝난 뒤 SetupAll을 한 번 더 실행");
                return;
            }
            var fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (fontAsset == null)
            {
                var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
                fontAsset = TMP_FontAsset.CreateFontAsset(font, 11, 1, GlyphRenderMode.RASTER_HINTED, 1024, 1024, AtlasPopulationMode.Dynamic, true);
                fontAsset.name = "Galmuri11 Pixel";
                AssetDatabase.CreateAsset(fontAsset, FontAssetPath);
                var atlas = fontAsset.atlasTextures[0];
                atlas.name = "Galmuri11 Pixel Atlas";
                atlas.filterMode = FilterMode.Point;
                AssetDatabase.AddObjectToAsset(atlas, fontAsset);
                fontAsset.material.name = "Galmuri11 Pixel Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
                EditorUtility.SetDirty(fontAsset);
            }

            var settings = AssetDatabase.FindAssets("t:TMP_Settings").Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<TMP_Settings>).FirstOrDefault(s => s != null);
            if (settings == null)
            {
                Debug.LogWarning("[ProjectSetup] TMP Settings 없음 — TMP Essential Resources 임포트 후 다시 실행");
                return;
            }
            var so = new SerializedObject(settings);
            so.FindProperty("m_defaultFontAsset").objectReferenceValue = fontAsset;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ───────────── 월드 RenderTexture ─────────────

        public static void EnsureWorldTexture()
        {
            if (File.Exists(WorldTexturePath)) return;
            var rt = new RenderTexture(RenderWidth, RenderHeight, 24)
            {
                name = "WorldView",
                filterMode = FilterMode.Point,
                antiAliasing = 1,
                useMipMap = false,
            };
            AssetDatabase.CreateAsset(rt, WorldTexturePath);
        }

        // ───────────── 외부 에셋 분할 (로컬 전용) ─────────────

        struct Cut
        {
            public string Name;
            public int X, YTop, W, H;
            public Cut(string name, int x, int yTop, int w, int h) { Name = name; X = x; YTop = yTop; W = w; H = h; }
        }

        static string FindThirdParty(string fileName)
        {
            if (!AssetDatabase.IsValidFolder(ThirdParty)) return null;
            return AssetDatabase.FindAssets("t:Texture2D", new[] { ThirdParty }).Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(p => Path.GetFileName(p) == fileName);
        }

        /// <summary>외부 스프라이트 시트를 이름 있는 스프라이트로 분할한다 (좌표는 왼쪽 위 원점, 픽셀).</summary>
        [MenuItem("SlotRogue/Setup/Slice Third Party")]
        public static void SliceThirdParty()
        {
            var weapons = new List<Cut>();
            for (int r = 0; r < 4; r++)
            for (int c = 0; c < 7; c++)
                weapons.Add(new Cut($"weapon_{c}_{r}", c * 16, r * 16, 16, 16));
            Slice("Iconset_basic.png", weapons, 100f / 6f);

            var chips = new List<Cut>();
            string[] colors = { "Navy", "Yellow", "Red", "Blue" };
            for (int color = 0; color < 4; color++)
            {
                int rowTop = 8 + 16 * color;
                for (int height = 1; height <= 4; height++)
                {
                    int h = 7 + 2 * height;
                    chips.Add(new Cut($"chips_{colors[color]}_{height}", 8 * height, rowTop + 15 - h, 8, h));
                }
                chips.Add(new Cut($"chip_{colors[color]}", 0, 16 * color + 16, 6, 7));
            }
            Slice("Chips.png", chips, 100f / 6f);

            var dealer = new List<Cut>();
            for (int f = 0; f < 4; f++) dealer.Add(new Cut($"dealer_{f}", 82, 9 + 40 * f, 30, 39));
            Slice("Dealer.png", dealer, 100f / 6f);

            Slice("Cards_Hearts.png", new List<Cut> { new Cut("joker_card", 199, 71, 34, 50) }, 100f / 6f);
        }

        static void Slice(string fileName, List<Cut> cuts, float ppu)
        {
            var path = FindThirdParty(fileName);
            if (path == null) { Debug.LogWarning($"[ProjectSetup] 외부 에셋 없음: {fileName} (기본 그래픽 사용)"); return; }
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Multiple;
            ti.spritePixelsPerUnit = ppu;
            ti.filterMode = FilterMode.Point;
            ti.SaveAndReimport();

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var dp = factory.GetSpriteEditorDataProviderFromObject(ti);
            dp.InitSpriteEditorDataProvider();
            var existing = dp.GetSpriteRects().ToDictionary(r => r.name, r => r.spriteID);
            var tp = dp.GetDataProvider<ITextureDataProvider>();
            tp.GetTextureActualWidthAndHeight(out _, out int texH);
            var rects = cuts.Select(c => new SpriteRect
            {
                name = c.Name,
                rect = new Rect(c.X, texH - c.YTop - c.H, c.W, c.H),
                alignment = SpriteAlignment.Center,
                pivot = new Vector2(0.5f, 0.5f),
                // 이름이 같으면 ID 유지 → 프리팹·카탈로그의 참조가 깨지지 않는다
                spriteID = existing.TryGetValue(c.Name, out var id) ? id : GUID.Generate(),
            }).ToArray();
            dp.SetSpriteRects(rects);
            var names = dp.GetDataProvider<ISpriteNameFileIdDataProvider>();
            names?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            dp.Apply();
            ti.SaveAndReimport();
        }

        static Sprite ThirdPartySprite(string fileName, string spriteName)
        {
            var path = FindThirdParty(fileName);
            if (path == null) return null;
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault(s => s.name == spriteName);
        }

        // ───────────── VisualCatalog ─────────────

        /// <summary>표시 정보 에셋. 외부 에셋 참조는 매번 다시 채운다 (새로 받은 저장소에서 외부 에셋을 넣은 뒤 실행).</summary>
        [MenuItem("SlotRogue/Setup/Visual Catalog")]
        public static void EnsureCatalog()
        {
            Directory.CreateDirectory(Root + "/Data");
            var catalog = AssetDatabase.LoadAssetAtPath<VisualCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<VisualCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            Sprite External(SymbolType s)
            {
                switch (s)
                {
                    case SymbolType.Revolver: return ThirdPartySprite("Iconset_basic.png", "weapon_0_0");
                    case SymbolType.BloodKnife: return ThirdPartySprite("Iconset_basic.png", "weapon_5_3");
                    case SymbolType.SteelChip: return ThirdPartySprite("Chips.png", "chips_Blue_4");
                    case SymbolType.GoldenChip: return ThirdPartySprite("Chips.png", "chips_Yellow_4");
                    case SymbolType.Joker: return ThirdPartySprite("Cards_Hearts.png", "joker_card");
                    default: return null;
                }
            }

            var symbols = ((SymbolType[])Enum.GetValues(typeof(SymbolType))).Select(s => new VisualCatalog.SymbolEntry
            {
                Symbol = s,
                Icon = External(s),
                FallbackIcon = AssetDatabase.LoadAssetAtPath<Sprite>(SymbolIconBaker.PathFor(s)),
                Color = Theme.SymbolColor(s),
            }).ToArray();

            var frames = Enumerable.Range(0, 4).Select(f => ThirdPartySprite("Dealer.png", $"dealer_{f}")).Where(s => s != null).ToArray();
            var floors = new[]
            {
                new VisualCatalog.DealerFloor { Label = "취한 도박꾼", Tint = new Color(1f, 0.82f, 0.74f) },
                new VisualCatalog.DealerFloor { Label = "카드 카운터", Tint = new Color(0.72f, 0.84f, 1f) },
                new VisualCatalog.DealerFloor { Label = "심연의 딜러", Tint = new Color(0.32f, 0.27f, 0.33f), RedEyes = true },
            };
            // 층 전용 딜러 (Tools/AssetGen으로 만든 Art/Dealer/Floor<N>/frame_*.png): 그림 자체 색을 쓰고 덧씌우는 눈은 끈다
            for (int f = 0; f < floors.Length; f++)
            {
                string dir = $"{Root}/Art/Dealer/Floor{f}";
                if (!AssetDatabase.IsValidFolder(dir)) continue;
                var own = AssetDatabase.FindAssets("t:Sprite", new[] { dir }).Select(AssetDatabase.GUIDToAssetPath)
                    .Where(p => Path.GetFileName(p).StartsWith("frame_")).OrderBy(p => p, StringComparer.Ordinal)
                    .Select(AssetDatabase.LoadAssetAtPath<Sprite>).Where(sp => sp != null).ToArray();
                if (own.Length == 0) continue;
                floors[f].Frames = own;
                floors[f].Tint = Color.white;
                floors[f].RedEyes = false;
            }
            string[] colors = { "Navy", "Yellow", "Red", "Blue" };
            var chips = new List<Sprite>();
            foreach (var c in colors)
                for (int h = 1; h <= 4; h++) chips.Add(ThirdPartySprite("Chips.png", $"chips_{c}_{h}"));

            // 유물 아이콘: Shop 모듈이 구운 Art/Icons/Relics/<RelicType>.png (없으면 기존 값 유지)
            var relics = ((RelicType[])Enum.GetValues(typeof(RelicType))).Select(r => new VisualCatalog.RelicEntry
            {
                Relic = r,
                Icon = AssetDatabase.LoadAssetAtPath<Sprite>($"{Root}/Art/Icons/Relics/{r}.png"),
            }).Where(e => e.Icon != null).ToArray();

            catalog.EditorSet(symbols, relics.Length > 0 ? relics : null, frames, floors, chips.ToArray());
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
        }

        // ───────────── Casino 씬 (없을 때만 생성) ─────────────

        [MenuItem("SlotRogue/Setup/Create Casino Scene (if missing)")]
        public static void EnsureCasinoScene()
        {
            if (!File.Exists(CasinoScenePath)) CreateCasinoScene();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(CasinoScenePath, true) };
        }

        static void CreateCasinoScene()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CasinoScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.07f, 0.075f, 0.1f);
            RenderSettings.skybox = null;
            RenderSettings.fog = false;

            // ── 게임 매니저 ──
            var managerGo = new GameObject("GameManager");
            var manager = managerGo.AddComponent<GameManager>();
            var sequencer = managerGo.AddComponent<Sequencer>();
            var input = managerGo.AddComponent<GameInput>();
            Set(input, "actions", AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath));

            // ── 월드: 모듈 프리팹이 놓일 자리 ──
            var world = new GameObject("World").transform;
            Child(world, "TableSpot", Vector3.zero, Quaternion.identity);
            Child(world, "SlotSpot", new Vector3(-1.6f, 0f, 0.5f), Quaternion.Euler(0f, -20f, 0f));
            Child(world, "ShopSpot", new Vector3(0f, 0f, -6.5f), Quaternion.identity);

            // 임시 바닥·조명 — Table 모듈의 방 프리팹이 들어오면 지운다
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "TempFloor";
            floor.transform.SetParent(world, false);
            floor.transform.localScale = new Vector3(1.2f, 1f, 1.6f);
            var lightGo = new GameObject("KeyLight");
            lightGo.transform.SetParent(world, false);
            lightGo.transform.position = new Vector3(0f, 3.2f, 0.4f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 9f;
            light.intensity = 2.2f;
            light.color = new Color(1f, 0.86f, 0.66f);
            light.shadows = LightShadows.Soft;

            // ── 카메라 ──
            var stageGo = new GameObject("Stage");
            var stage = stageGo.AddComponent<Stage>();
            var seat = Child(stageGo.transform, "SeatPose", new Vector3(0f, 2.3f, -3.6f), Quaternion.identity);
            seat.LookAt(new Vector3(0f, 0.75f, 0.6f));
            var rigGo = new GameObject("CameraRig");
            rigGo.transform.SetParent(stageGo.transform, false);
            rigGo.transform.SetPositionAndRotation(seat.position, seat.rotation);
            var rig = rigGo.AddComponent<CameraRig>();
            var camGo = new GameObject("WorldCamera") { tag = "MainCamera" };
            camGo.transform.SetParent(rigGo.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Theme.Background;
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 60f;
            cam.targetTexture = AssetDatabase.LoadAssetAtPath<RenderTexture>(WorldTexturePath);
            camGo.AddComponent<AudioListener>();
            Set(rig, "worldCamera", cam);
            Set(rig, "seatPose", seat);

            var clearGo = new GameObject("ScreenClear");
            clearGo.transform.SetParent(stageGo.transform, false);
            var clear = clearGo.AddComponent<Camera>();
            clear.clearFlags = CameraClearFlags.SolidColor;
            clear.backgroundColor = Color.black;
            clear.cullingMask = 0;
            clear.depth = -100;

            // ── UI ──
            var canvasGo = new GameObject("Canvas", typeof(RectTransform));
            canvasGo.transform.SetParent(stageGo.transform, false);
            canvasGo.layer = LayerMask.NameToLayer("UI");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = false;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var shake = Layer(canvasGo.transform, "ShakeRoot");
            var viewGo = new GameObject("WorldView", typeof(RectTransform), typeof(RawImage));
            viewGo.layer = canvasGo.layer;
            viewGo.transform.SetParent(shake, false);
            var view = viewGo.GetComponent<RawImage>();
            view.texture = cam.targetTexture;
            view.raycastTarget = false;
            Stretch(view.rectTransform);
            var slotExit = Point(shake, "SlotCardExit");
            var intent = Point(shake, "DealerIntent");
            var hit = Point(shake, "DealerHit");

            var hud = Layer(canvasGo.transform, "HudLayer");
            var slotUi = Layer(canvasGo.transform, "SlotUiLayer");
            var hand = Layer(canvasGo.transform, "HandLayer");
            var overlay = Layer(canvasGo.transform, "OverlayLayer");
            var fx = Layer(canvasGo.transform, "FxLayer");

            var es = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(InputSystemUIInputModule));
            es.transform.SetParent(stageGo.transform, false);

            Set(stage, "worldCamera", cam);
            Set(stage, "cameraRig", rig);
            Set(stage, "canvas", canvas);
            Set(stage, "worldView", view);
            Set(stage, "shakeRoot", shake);
            Set(stage, "hudLayer", hud);
            Set(stage, "slotUiLayer", slotUi);
            Set(stage, "handLayer", hand);
            Set(stage, "overlayLayer", overlay);
            Set(stage, "fxLayer", fx);
            Set(stage, "slotCardExit", slotExit);
            Set(stage, "dealerIntent", intent);
            Set(stage, "dealerHit", hit);

            Set(manager, "stage", stage);
            Set(manager, "catalog", AssetDatabase.LoadAssetAtPath<VisualCatalog>(CatalogPath));
            Set(manager, "sequencer", sequencer);
            Set(manager, "input", input);

            EditorSceneManager.SaveScene(scene, CasinoScenePath);
        }

        // ───────────── 유틸 ─────────────

        /// <summary>private [SerializeField] 필드에 참조 연결.</summary>
        public static void Set(UnityEngine.Object target, string field, UnityEngine.Object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null) throw new ArgumentException($"{target.GetType().Name}.{field} 없음");
            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Transform Child(Transform parent, string name, Vector3 pos, Quaternion rot)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.SetPositionAndRotation(pos, rot);
            return t;
        }

        static RectTransform Layer(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            Stretch(rt);
            return rt;
        }

        static RectTransform Point(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.zero;
            return rt;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
