using System.Collections;
using UnityEngine;

namespace SlotRogue.Game
{
    /// <summary>
    /// 월드 카메라의 부모 (Casino 씬 "CameraRig"). 전투 중에는 좌석 포즈(<see cref="SeatPose"/>, 씬에서 옮겨 조정)에 앉아 있고,
    /// 상점에서는 1인칭 컨트롤러가 이 오브젝트를 움직인다. 카메라 자체의 로컬 변환은 흔들림 등 연출용(평소 0).
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        [SerializeField] Camera worldCamera;
        [Tooltip("전투 시 카메라 위치·방향. 씬에서 이 Transform을 옮기면 좌석 시점이 바뀐다.")]
        [SerializeField] Transform seatPose;

        public Camera Camera => worldCamera;
        public Transform SeatPose => seatPose;

        /// <summary>좌석 포즈로 즉시 이동하고 카메라 로컬 변환을 초기화.</summary>
        public void SnapToSeat()
        {
            transform.SetPositionAndRotation(seatPose.position, seatPose.rotation);
            worldCamera.transform.localPosition = Vector3.zero;
            worldCamera.transform.localRotation = Quaternion.identity;
        }

        /// <summary>현재 위치에서 목표 포즈로 부드럽게 이동.</summary>
        public IEnumerator MoveTo(Vector3 position, Quaternion rotation, float duration)
        {
            var p0 = transform.position;
            var r0 = transform.rotation;
            yield return Tween.Run(duration, k =>
            {
                transform.SetPositionAndRotation(Vector3.LerpUnclamped(p0, position, k), Quaternion.SlerpUnclamped(r0, rotation, k));
            }, Ease.InOutQuad);
        }

        public IEnumerator MoveToSeat(float duration)
        {
            yield return MoveTo(seatPose.position, seatPose.rotation, duration);
            SnapToSeat();
        }
    }
}
