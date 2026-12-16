using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SlotRogue.View
{
    /// <summary>
    /// 카메라·캔버스·앵커 뼈대. 모듈은 자기 오브젝트를 아래 레이어/영역 밑에 만든다.
    ///
    /// 화면은 전부 캔버스(기준 해상도 1920×1080, Screen Space Overlay) 안의 2D 픽셀 그림이다.
    /// 아트 1픽셀 = 캔버스 <see cref="PixelScale"/>(6)단위 → 논리 해상도 320×180, 1080p 6배 / 720p 4배.
    /// 위치·크기는 6의 배수로 맞춰야 픽셀이 고르게 나온다.
    ///
    /// 레이어 (아래일수록 위에 그려짐):
    ///   ShakeRoot/WorldLayer (배경·테이블·딜러·슬롯 머신, 화면 흔들림은 ShakeRoot만 움직인다)
    ///   → HudLayer → SlotUiLayer → HandLayer → OverlayLayer → FxLayer
    ///
    /// WorldLayer 안의 영역 (캔버스 좌표, 왼쪽 아래 원점, 각 영역의 pivot은 중앙):
    ///   TableArea  x 0~1920,   y 0~612   — 테이블 (윗변 y=612)
    ///   DealerArea x 780~1140, y 420~888 — 딜러 (하반신은 테이블 뒤, 머리가 상단 HUD에 가리지 않게)
    ///   SlotArea   x 48~528,   y 300~876 — 슬롯 머신 캐비닛
    /// 다른 모듈이 참조하는 지점 (담당 모듈이 위치를 옮겨도 됨, 사용하는 쪽은 매번 현재 위치를 읽는다):
    ///   SlotCardExit (SlotArea 안) — 정산된 카드가 나오는 배출구
    ///   DealerIntent (DealerArea 안) — 딜러 의도 아이콘 위치
    ///   DealerHit    (DealerArea 안) — 딜러 피격 숫자 위치
    ///
    /// ※ 3D 멤버(Camera 제외: World·TableRoot·SlotAnchor·DealerAnchor·CameraPivot·WorldToLayer)는
    ///   2D 전환 중 컴파일 유지용이며 전환이 끝나면 제거한다. 새 코드에서 쓰지 말 것.
    /// </summary>
    public sealed class SceneRig
    {
        public const float ReferenceWidth = 1920f;
        public const float ReferenceHeight = 1080f;

        /// <summary>아트 1픽셀 = 캔버스 몇 단위인가.</summary>
        public const int PixelScale = 6;
        /// <summary>픽셀 스프라이트의 pixelsPerUnit. 캔버스 referencePixelsPerUnit(100) / PixelScale.</summary>
        public const float PixelPPU = 100f / PixelScale;

        public RectTransform ShakeRoot { get; private set; }
        public RectTransform WorldLayer { get; private set; }
        public RectTransform TableArea { get; private set; }
        public RectTransform DealerArea { get; private set; }
        public RectTransform SlotArea { get; private set; }
        public RectTransform SlotCardExit { get; private set; }
        public RectTransform DealerIntent { get; private set; }
        public RectTransform DealerHit { get; private set; }

        public Camera Camera { get; private set; }
        public Transform CameraPivot { get; private set; }
        public Transform World { get; private set; }
        public Transform TableRoot { get; private set; }
        public Transform SlotAnchor { get; private set; }
        public Transform DealerAnchor { get; private set; }

        public Canvas Canvas { get; private set; }
        public RectTransform HudLayer { get; private set; }
        public RectTransform SlotUiLayer { get; private set; }
        public RectTransform HandLayer { get; private set; }
        public RectTransform OverlayLayer { get; private set; }
        public RectTransform FxLayer { get; private set; }

        public static SceneRig Build(Transform root)
        {
            DisableSceneDefaults();
            var rig = new SceneRig();

            // ── 3D ──
            rig.World = new GameObject("World").transform;
            rig.World.SetParent(root, false);
            rig.TableRoot = Child(rig.World, "TableRoot", Vector3.zero);
            rig.SlotAnchor = Child(rig.World, "SlotAnchor", new Vector3(-1.6f, 0f, 0.5f));
            rig.SlotAnchor.localRotation = Quaternion.Euler(0f, -20f, 0f); // 정면(-z)이 테이블 중앙·플레이어 쪽을 보도록
            rig.DealerAnchor = Child(rig.World, "DealerAnchor", new Vector3(0f, 0f, 2.4f));

            rig.CameraPivot = Child(rig.World, "CameraPivot", new Vector3(0f, 2.3f, -3.6f));
            rig.CameraPivot.LookAt(new Vector3(0f, 0.75f, 0.6f));
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(rig.CameraPivot, false);
            rig.Camera = camGo.AddComponent<Camera>();
            rig.Camera.clearFlags = CameraClearFlags.SolidColor;
            rig.Camera.backgroundColor = Theme.Background;
            rig.Camera.fieldOfView = 50f;
            rig.Camera.nearClipPlane = 0.05f;
            rig.Camera.farClipPlane = 60f;
            camGo.AddComponent<AudioListener>();

            // ── 2D ──
            var canvasGo = new GameObject("Canvas", typeof(RectTransform));
            canvasGo.transform.SetParent(root, false);
            canvasGo.layer = LayerMask.NameToLayer("UI");
            rig.Canvas = canvasGo.AddComponent<Canvas>();
            rig.Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            rig.ShakeRoot = Layer(canvasGo.transform, "ShakeRoot");
            rig.WorldLayer = Layer(rig.ShakeRoot, "WorldLayer");
            rig.TableArea = Area(rig.WorldLayer, "TableArea", 0, 0, 1920, 612);
            rig.DealerArea = Area(rig.WorldLayer, "DealerArea", 780, 420, 360, 468);
            rig.SlotArea = Area(rig.WorldLayer, "SlotArea", 48, 300, 480, 576);
            rig.SlotCardExit = Point(rig.SlotArea, "SlotCardExit", new Vector2(0f, -204f));
            rig.DealerIntent = Point(rig.DealerArea, "DealerIntent", new Vector2(0f, 270f));
            rig.DealerHit = Point(rig.DealerArea, "DealerHit", new Vector2(0f, 60f));

            rig.HudLayer = Layer(canvasGo.transform, "HudLayer");
            rig.SlotUiLayer = Layer(canvasGo.transform, "SlotUiLayer");
            rig.HandLayer = Layer(canvasGo.transform, "HandLayer");
            rig.OverlayLayer = Layer(canvasGo.transform, "OverlayLayer");
            rig.FxLayer = Layer(canvasGo.transform, "FxLayer");

            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                es.transform.SetParent(root, false);
            }
            return rig;
        }

        /// <summary>
        /// target(예: SlotCardExit) 기준 offset 지점을 layer의 로컬 좌표로. 레이어가 달라도(흔들림 포함) 화면상 같은 점.
        /// </summary>
        public Vector2 ToLayer(RectTransform target, Vector2 offset, RectTransform layer)
        {
            var world = target.TransformPoint(offset);
            return layer.InverseTransformPoint(world);
        }

        /// <summary>[2D 전환 중 임시] 월드 좌표 → 캔버스 레이어의 로컬 좌표.</summary>
        public Vector2 WorldToLayer(Vector3 worldPos, RectTransform layer)
        {
            Vector3 screen = Camera.WorldToScreenPoint(worldPos);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, screen, null, out var local);
            return local;
        }

        /// <summary>씬에 기본으로 있던 카메라/조명은 끈다 (조명은 TableView가 담당).</summary>
        static void DisableSceneDefaults()
        {
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) cam.gameObject.SetActive(false);
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) light.gameObject.SetActive(false);
        }

        static Transform Child(Transform parent, string name, Vector3 localPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        static RectTransform Layer(Transform parent, string name)
        {
            var rt = UIFactory.Rect(parent, name);
            UIFactory.Stretch(rt);
            return rt;
        }

        /// <summary>캔버스 왼쪽 아래 원점 기준 (x, y, w, h) 영역. pivot은 중앙.</summary>
        static RectTransform Area(RectTransform parent, string name, float x, float y, float w, float h)
        {
            var rt = UIFactory.Rect(parent, name);
            UIFactory.Place(rt, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(x + w * 0.5f, y + h * 0.5f), new Vector2(w, h));
            return rt;
        }

        static RectTransform Point(RectTransform parent, string name, Vector2 local)
        {
            var rt = UIFactory.Rect(parent, name);
            UIFactory.Place(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), local, Vector2.zero);
            return rt;
        }
    }
}
