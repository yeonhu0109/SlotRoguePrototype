using UnityEngine;
using UnityEngine.InputSystem;

namespace SlotRogue.Game
{
    /// <summary>
    /// 상점 1인칭 이동 (ShopArea 프리팹의 "Player", CharacterController 포함). 이 오브젝트(발 위치)가 움직이고,
    /// 매 프레임 카메라 리그(<see cref="CameraRig"/>)를 눈 높이·시선에 맞춘다.
    /// 입력: Shop/Move(WASD), Shop/Look(마우스 델타 — 커서가 잠겼을 때만). 커서 잠금은 ShopModule이 정한다.
    /// <see cref="Active"/>가 false면 아무것도 하지 않는다 (전투 중 카메라는 좌석 자세).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonController : MonoBehaviour
    {
        [SerializeField] CharacterController body;
        [SerializeField] float eyeHeight = 1.6f;
        [SerializeField] float speed = 2.6f;
        [SerializeField] float gravity = 12f;
        [Tooltip("마우스 1픽셀당 회전 (도)")]
        [SerializeField] float lookSensitivity = 0.12f;
        [SerializeField] float pitchLimit = 70f;

        Transform pivot;
        InputAction move, look;
        ShopArea area;
        Vector3 startEye;
        float yaw, pitch, fallSpeed;

        public bool Active { get; private set; }
        public float EyeHeight => eyeHeight;
        public Vector3 Eye => transform.position + Vector3.up * eyeHeight;
        public static bool CursorLocked => Cursor.lockState == CursorLockMode.Locked;

        void Awake()
        {
            if (body == null) body = GetComponent<CharacterController>();
            body.enabled = false; // 전투 중에는 충돌체도 끈다
        }

        /// <summary>눈 위치·시선으로 걷기 시작 (발 = 눈 - eyeHeight). 커서를 잠근다.</summary>
        public void Begin(Transform cameraPivot, GameInput input, ShopArea walkArea, Vector3 eye, float startYaw, float startPitch)
        {
            pivot = cameraPivot;
            move = input != null ? input.Find("Shop/Move") : null;
            look = input != null ? input.Find("Shop/Look") : null;
            area = walkArea;
            startEye = eye;
            body.enabled = false;
            transform.position = eye - Vector3.up * eyeHeight;
            yaw = startYaw;
            pitch = startPitch;
            fallSpeed = 0f;
            body.enabled = true;
            Active = true;
            SetCursorLocked(true);
            ApplyPivot();
        }

        /// <summary>걷기 종료: 충돌체 끄고 커서 해제. 여러 번 불러도 안전.</summary>
        public void End()
        {
            Active = false;
            if (body != null) body.enabled = false;
            SetCursorLocked(false);
        }

        public static void SetCursorLocked(bool on)
        {
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
        }

        void Update()
        {
            if (!Active) return;

            if (CursorLocked && look != null)
            {
                var d = look.ReadValue<Vector2>();
                yaw += d.x * lookSensitivity;
                pitch = Mathf.Clamp(pitch - d.y * lookSensitivity, -pitchLimit, pitchLimit);
            }

            var input = move != null ? move.ReadValue<Vector2>() : Vector2.zero;
            var dir = new Vector3(input.x, 0f, input.y);
            if (dir.sqrMagnitude > 1f) dir.Normalize();
            var velocity = Quaternion.Euler(0f, yaw, 0f) * dir * speed;
            fallSpeed = body.isGrounded ? 1f : fallSpeed + gravity * Time.deltaTime;
            velocity.y = -fallSpeed;
            body.Move(velocity * Time.deltaTime);

            if (area != null)
            {
                var clamped = area.ClampWalk(transform.position, out bool fellOut);
                if (fellOut) clamped = startEye - Vector3.up * eyeHeight; // 바닥 밖으로 떨어지면 시작 지점으로
                if (fellOut || (clamped - transform.position).sqrMagnitude > 1e-6f)
                {
                    body.enabled = false;
                    transform.position = clamped;
                    body.enabled = true;
                    if (fellOut) fallSpeed = 0f;
                }
            }
        }

        void LateUpdate()
        {
            if (Active) ApplyPivot();
        }

        void ApplyPivot()
        {
            if (pivot == null) return;
            pivot.SetPositionAndRotation(Eye, Quaternion.Euler(pitch, yaw, 0f));
        }
    }
}
