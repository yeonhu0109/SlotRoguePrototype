using UnityEngine;

namespace SlotRogue.Game
{
    /// <summary>카메라(MainCamera = 월드 카메라)를 바라보는 쿼드 (전구·후광·불씨). YawOnly면 세로축만 회전 (빛기둥).</summary>
    public sealed class TableBillboard : MonoBehaviour
    {
        [SerializeField] bool yawOnly;

        Camera cam;

        void LateUpdate()
        {
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            var d = transform.position - cam.transform.position;
            if (yawOnly) d.y = 0f;
            if (d.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(d, Vector3.up);
        }
    }
}
