using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SlotRogue.View
{
    /// <summary>
    /// 카메라·캔버스·앵커 뼈대. 모듈은 자기 오브젝트를 아래 레이어/월드 밑에 만든다.
    ///
    /// 3D 월드(World 아래: 방·테이블·슬롯 머신·딜러 빌보드·상점)는 <see cref="Camera"/>가
    /// <see cref="RenderWidth"/>×<see cref="RenderHeight"/>(320×180) RenderTexture에 그리고,
    /// WorldLayer의 전체 화면 RawImage(<see cref="WorldView"/>, Point 필터)가 정수 배(1080p 6배 / 720p 4배)로 확대한다.
    /// → 저해상도 픽셀 3D. 3D 머티리얼은 <see cref="Materials.PixelLit"/>(픽셀 텍스처)를 쓴다.
    ///
    /// UI는 캔버스(기준 1920×1080, Screen Space Overlay). 아트 1픽셀 = 캔버스 <see cref="PixelScale"/>(6)단위.
    /// 레이어 (아래일수록 위에 그려짐):
    ///   ShakeRoot/WorldLayer (3D 화면, 흔들림은 ShakeRoot만 움직인다)
    ///   → HudLayer → SlotUiLayer → HandLayer → OverlayLayer → FxLayer
    ///
    /// 3D 기준 배치 (월드 좌표, 미터): 테이블 중앙 원점, 딜러 DealerAnchor (0,0,2.4), 슬롯 SlotAnchor (-1.6,0,0.5),
    /// 전투 시 카메라는 <see cref="SeatPosition"/>에서 <see cref="SeatLookAt"/>를 본다. 상점(1인칭)은 CameraPivot을 직접 움직인다.
    ///
    /// UI가 따라가는 지점: SlotCardExit(카드 배출구) / DealerIntent(의도 아이콘) / DealerHit(피격 숫자).
    /// 담당 모듈이 <see cref="Follow"/>로 3D Transform에 붙이면 매 프레임 화면 위치로 옮겨진다. 쓰는 쪽은 매번 현재 위치를 읽는다.
    ///
    /// ※ TableArea·DealerArea·SlotArea는 2D 시절 영역으로, 3D 전환이 끝나면 제거한다. 새 코드에서 쓰지 말 것.
    /// </summary>
    public sealed class SceneRig
    {
        public const float ReferenceWidth = 1920f;
        public const float ReferenceHeight = 1080f;

        /// <summary>아트 1픽셀 = 캔버스 몇 단위인가.</summary>
        public const int PixelScale = 6;
        /// <summary>픽셀 스프라이트의 pixelsPerUnit. 캔버스 referencePixelsPerUnit(100) / PixelScale.</summary>
        public const float PixelPPU = 100f / PixelScale;

        /// <summary>3D 렌더 해상도 (픽셀 3D).</summary>
        public const int RenderWidth = 320;
        public const int RenderHeight = 180;

        /// <summary>전투 시(테이블에 앉은) 카메라 위치와 바라보는 점.</summary>
        public static readonly Vector3 SeatPosition = new Vector3(0f, 2.3f, -3.6f);
        public static readonly Vector3 SeatLookAt = new Vector3(0f, 0.75f, 0.6f);

        public RectTransform ShakeRoot { get; private set; }
        public RectTransform WorldLayer { get; private set; }
        public RectTransform TableArea { get; private set; }
        public RectTransform DealerArea { get; private set; }
        public RectTransform SlotArea { get; private set; }
        public RectTransform SlotCardExit { get; private set; }
        public RectTransform DealerIntent { get; private set; }
        public RectTransform DealerHit { get; private set; }

        /// <summary>3D 화면을 보여주는 전체 화면 RawImage (WorldLayer 맨 뒤).</summary>
        public RawImage WorldView { get; private set; }
        public RenderTexture WorldTexture { get; private set; }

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

            rig.CameraPivot = Child(rig.World, "CameraPivot", SeatPosition);
            rig.CameraPivot.LookAt(SeatLookAt);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(rig.CameraPivot, false);
            rig.Camera = camGo.AddComponent<Camera>();
            rig.Camera.clearFlags = CameraClearFlags.SolidColor;
            rig.Camera.backgroundColor = Theme.Background;
            rig.Camera.fieldOfView = 50f;
            rig.Camera.nearClipPlane = 0.05f;
            rig.Camera.farClipPlane = 60f;
            camGo.AddComponent<AudioListener>();

            rig.WorldTexture = new RenderTexture(RenderWidth, RenderHeight, 24)
            {
                name = "WorldTexture",
                filterMode = FilterMode.Point,
                antiAliasing = 1,
            };
            rig.Camera.targetTexture = rig.WorldTexture;

            // 화면 자체는 이 카메라가 검게 지운다 (월드 카메라는 RenderTexture로만 그림)
            var clearGo = new GameObject("ScreenClear");
            clearGo.transform.SetParent(root, false);
            var clear = clearGo.AddComponent<Camera>();
            clear.clearFlags = CameraClearFlags.SolidColor;
            clear.backgroundColor = Color.black;
            clear.cullingMask = 0;
            clear.depth = -100;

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
            var viewGo = new GameObject("WorldView", typeof(RectTransform), typeof(RawImage));
            viewGo.transform.SetParent(rig.WorldLayer, false);
            rig.WorldView = viewGo.GetComponent<RawImage>();
            rig.WorldView.texture = rig.WorldTexture;
            rig.WorldView.raycastTarget = false;
            UIFactory.Stretch(rig.WorldView.rectTransform);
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

            root.gameObject.AddComponent<RigDriver>().Rig = rig;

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

        /// <summary>월드 좌표 → 캔버스 레이어의 로컬 좌표 (WorldView 기준이라 흔들림도 반영).</summary>
        public Vector2 WorldToLayer(Vector3 worldPos, RectTransform layer)
        {
            return layer.InverseTransformPoint(WorldToCanvasWorld(worldPos));
        }

        /// <summary>화면 좌표(예: Input.mousePosition) → 3D 광선. 3D 오브젝트 클릭·조준에 쓴다.</summary>
        public Ray ScreenRay(Vector2 screenPos)
        {
            var rt = WorldView.rectTransform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screenPos, null, out var local);
            var size = rt.rect.size;
            var viewport = new Vector2(local.x / size.x + rt.pivot.x, local.y / size.y + rt.pivot.y);
            return Camera.ViewportPointToRay(viewport);
        }

        /// <summary>
        /// UI 지점(SlotCardExit 등)을 3D Transform(+월드 오프셋)에 붙인다. 매 LateUpdate 화면 위치로 옮긴다.
        /// target이 null이면 해제(지점은 마지막 위치에 남는다).
        /// </summary>
        public void Follow(RectTransform point, Transform target, Vector3 worldOffset = default)
        {
            follows.RemoveAll(f => f.Point == point);
            if (target != null) follows.Add(new FollowEntry { Point = point, Target = target, Offset = worldOffset });
        }

        struct FollowEntry
        {
            public RectTransform Point;
            public Transform Target;
            public Vector3 Offset;
        }

        readonly List<FollowEntry> follows = new List<FollowEntry>();

        internal void SyncFollows()
        {
            for (int i = follows.Count - 1; i >= 0; i--)
            {
                var f = follows[i];
                if (f.Point == null || f.Target == null) { follows.RemoveAt(i); continue; }
                f.Point.position = WorldToCanvasWorld(f.Target.position + f.Offset);
            }
        }

        Vector3 WorldToCanvasWorld(Vector3 worldPos)
        {
            var vp = Camera.WorldToViewportPoint(worldPos);
            var rt = WorldView.rectTransform;
            var size = rt.rect.size;
            var local = new Vector2((vp.x - rt.pivot.x) * size.x, (vp.y - rt.pivot.y) * size.y);
            return rt.TransformPoint(local);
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

    /// <summary>SceneRig의 매 프레임 처리 (UI 지점 따라가기).</summary>
    sealed class RigDriver : MonoBehaviour
    {
        public SceneRig Rig;
        void LateUpdate() => Rig?.SyncFollows();
    }
}
