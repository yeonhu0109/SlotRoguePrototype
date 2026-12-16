using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SlotRogue.View
{
    /// <summary>
    /// 카메라·캔버스·앵커 뼈대. 모듈은 자기 오브젝트를 아래 루트/레이어 밑에 만든다.
    ///
    /// 월드 좌표(미터, y-up): 테이블 윗면 y=0, 플레이어는 -z 쪽, 딜러는 +z 쪽.
    ///   SlotAnchor   (-1.6, 0, 0.5), y축 -20° — 슬롯 머신 바닥 중앙 (테이블 왼쪽, 정면이 플레이어 쪽을 향함)
    ///   DealerAnchor (0, 0, 2.4)   — 딜러 발밑 중앙 (테이블 너머)
    /// 카메라는 CameraPivot의 자식. 화면 흔들림은 Camera.transform.localPosition만 건드릴 것.
    ///
    /// 캔버스(기준 해상도 1920×1080, Screen Space Overlay) 레이어, 아래일수록 위에 그려짐:
    ///   HudLayer → SlotUiLayer → HandLayer → OverlayLayer → FxLayer
    /// </summary>
    public sealed class SceneRig
    {
        public const float ReferenceWidth = 1920f;
        public const float ReferenceHeight = 1080f;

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

        /// <summary>월드 좌표 → 캔버스 레이어의 로컬 좌표 (3D 오브젝트 위에 2D 연출을 띄울 때).</summary>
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
    }
}
