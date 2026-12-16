using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.Game
{
    /// <summary>
    /// 씬의 카메라·캔버스·UI 지점 참조 모음 (Casino 씬의 "Stage" 오브젝트). 모든 참조는 인스펙터에 연결돼 있다.
    ///
    /// 화면 구성:
    ///   월드 카메라(<see cref="WorldCamera"/>)가 Settings/WorldView.renderTexture(320×180, Point)에 그리고,
    ///   캔버스 맨 뒤 RawImage(<see cref="WorldView"/>)가 화면 전체로 확대한다 → 저해상도 픽셀 3D.
    ///   해상도는 RenderTexture 에셋 하나만 바꾸면 된다. Scene 창에서는 실제 3D 오브젝트가 그대로 보인다.
    /// UI 레이어 (아래일수록 위에 그려짐, 캔버스 기준 1920×1080):
    ///   ShakeRoot/WorldView → HudLayer → SlotUiLayer → HandLayer → OverlayLayer → FxLayer
    /// UI 지점: SlotCardExit(카드 배출구) / DealerIntent(의도 아이콘) / DealerHit(피격 숫자).
    ///   담당 모듈이 <see cref="Follow"/>로 3D Transform에 붙이면 매 프레임 화면 위치로 옮겨진다.
    /// </summary>
    public sealed class Stage : MonoBehaviour
    {
        /// <summary>UI 아트 1픽셀 = 캔버스 몇 단위인가 (1080p 기준 6 → 논리 320×180).</summary>
        public const int PixelScale = 6;

        [Header("3D")]
        [SerializeField] Camera worldCamera;
        [SerializeField] CameraRig cameraRig;

        [Header("UI")]
        [SerializeField] Canvas canvas;
        [SerializeField] RawImage worldView;
        [SerializeField] RectTransform shakeRoot;
        [SerializeField] RectTransform hudLayer;
        [SerializeField] RectTransform slotUiLayer;
        [SerializeField] RectTransform handLayer;
        [SerializeField] RectTransform overlayLayer;
        [SerializeField] RectTransform fxLayer;

        [Header("UI 지점 (모듈이 Follow로 3D에 붙임)")]
        [SerializeField] RectTransform slotCardExit;
        [SerializeField] RectTransform dealerIntent;
        [SerializeField] RectTransform dealerHit;

        public Camera WorldCamera => worldCamera;
        public CameraRig CameraRig => cameraRig;
        public Canvas Canvas => canvas;
        public RawImage WorldView => worldView;
        public RectTransform ShakeRoot => shakeRoot;
        public RectTransform HudLayer => hudLayer;
        public RectTransform SlotUiLayer => slotUiLayer;
        public RectTransform HandLayer => handLayer;
        public RectTransform OverlayLayer => overlayLayer;
        public RectTransform FxLayer => fxLayer;
        public RectTransform SlotCardExit => slotCardExit;
        public RectTransform DealerIntent => dealerIntent;
        public RectTransform DealerHit => dealerHit;

        // ───────────── 좌표 변환 ─────────────

        /// <summary>target 기준 offset 지점을 layer의 로컬 좌표로. 레이어가 달라도(흔들림 포함) 화면상 같은 점.</summary>
        public Vector2 ToLayer(RectTransform target, Vector2 offset, RectTransform layer) =>
            layer.InverseTransformPoint(target.TransformPoint(offset));

        /// <summary>월드 좌표 → 캔버스 레이어의 로컬 좌표 (WorldView 기준이라 흔들림도 반영).</summary>
        public Vector2 WorldToLayer(Vector3 worldPos, RectTransform layer) =>
            layer.InverseTransformPoint(WorldToCanvasWorld(worldPos));

        /// <summary>
        /// 화면 좌표(예: 마우스) → 3D 광선. 월드 카메라는 RenderTexture에 그리므로
        /// Camera.ScreenPointToRay 대신 이것을 써야 한다.
        /// </summary>
        public Ray ScreenRay(Vector2 screenPos)
        {
            var rt = worldView.rectTransform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screenPos, null, out var local);
            var size = rt.rect.size;
            var viewport = new Vector2(local.x / size.x + rt.pivot.x, local.y / size.y + rt.pivot.y);
            return worldCamera.ViewportPointToRay(viewport);
        }

        /// <summary>화면 중앙 광선 (1인칭 조준).</summary>
        public Ray CenterRay => worldCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        // ───────────── UI 지점 따라가기 ─────────────

        struct FollowEntry
        {
            public RectTransform Point;
            public Transform Target;
            public Vector3 Offset;
        }

        readonly List<FollowEntry> follows = new List<FollowEntry>();

        /// <summary>UI 지점을 3D Transform(+월드 오프셋)에 붙인다. target이 null이면 해제.</summary>
        public void Follow(RectTransform point, Transform target, Vector3 worldOffset = default)
        {
            follows.RemoveAll(f => f.Point == point);
            if (target != null) follows.Add(new FollowEntry { Point = point, Target = target, Offset = worldOffset });
        }

        void LateUpdate()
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
            var vp = worldCamera.WorldToViewportPoint(worldPos);
            var rt = worldView.rectTransform;
            var size = rt.rect.size;
            return rt.TransformPoint(new Vector2((vp.x - rt.pivot.x) * size.x, (vp.y - rt.pivot.y) * size.y));
        }

        // ───────────── 레이어 표시 ─────────────

        /// <summary>UI 레이어를 보이기/숨기기 (CanvasGroup, 입력도 막음). 상점에서 손패·슬롯 UI를 숨길 때.</summary>
        public void SetLayerVisible(RectTransform layer, bool visible)
        {
            var group = layer.GetComponent<CanvasGroup>();
            if (group == null) group = layer.gameObject.AddComponent<CanvasGroup>();
            group.alpha = visible ? 1f : 0f;
            group.interactable = visible;
            group.blocksRaycasts = visible;
        }
    }
}
