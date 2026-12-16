using UnityEngine;

namespace SlotRogue.View
{
    /// <summary>
    /// 상점 1인칭 이동. 이 오브젝트(발 위치)가 CharacterController로 움직이고, 매 프레임 CameraPivot을 눈 높이에 맞춘다.
    /// WASD 이동, 마우스 시점(상하 제한). 걷는 중에는 커서 잠금, Esc로 해제, 클릭으로 다시 잠금.
    /// <see cref="Active"/>가 false면 아무것도 하지 않는다 (전투 중 카메라는 ShopView/좌석이 소유).
    /// </summary>
    public sealed class FirstPersonController : MonoBehaviour
    {
        public const float EyeHeight = 1.6f;
        const float Speed = 2.6f, Gravity = 12f, LookSpeed = 2.2f, PitchLimit = 70f;

        public Transform Pivot;
        public bool Active { get; private set; }
        public float Yaw, Pitch;

        CharacterController cc;
        float fallSpeed;

        void Awake()
        {
            cc = gameObject.AddComponent<CharacterController>();
            cc.height = 1.75f;
            cc.radius = 0.28f;
            cc.center = new Vector3(0f, 0.875f, 0f);
            cc.stepOffset = 0.25f;
            cc.enabled = false;
        }

        /// <summary>눈 위치·시선으로 시작 (발 = 눈 - EyeHeight).</summary>
        public void Begin(Vector3 eye, float yaw, float pitch)
        {
            transform.position = eye - Vector3.up * EyeHeight;
            Yaw = yaw;
            Pitch = pitch;
            fallSpeed = 0f;
            cc.enabled = true;
            Active = true;
            Lock(true);
        }

        public void End()
        {
            Active = false;
            cc.enabled = false;
            Lock(false);
        }

        public bool CursorLocked => Cursor.lockState == CursorLockMode.Locked;

        static void Lock(bool on)
        {
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
        }

        public Vector3 Eye => transform.position + Vector3.up * EyeHeight;

        void Update()
        {
            if (!Active) return;

            if (Input.GetKeyDown(KeyCode.Escape)) Lock(false);
            else if (!CursorLocked && Input.GetMouseButtonDown(0)) Lock(true);

            if (CursorLocked)
            {
                Yaw += Input.GetAxis("Mouse X") * LookSpeed;
                Pitch = Mathf.Clamp(Pitch - Input.GetAxis("Mouse Y") * LookSpeed, -PitchLimit, PitchLimit);
            }

            var input = new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical"));
            if (input.sqrMagnitude > 1f) input.Normalize();
            var move = Quaternion.Euler(0f, Yaw, 0f) * input * Speed;
            fallSpeed = cc.isGrounded ? 1f : fallSpeed + Gravity * Time.deltaTime;
            move.y = -fallSpeed;
            cc.Move(move * Time.deltaTime);

            // 떨어져 나가면(콜라이더 밖) 상점 중앙으로 되돌린다
            if (transform.position.y < -5f)
            {
                cc.enabled = false;
                transform.position = new Vector3(0f, 0.1f, -6f);
                cc.enabled = true;
                fallSpeed = 0f;
            }
        }

        void LateUpdate()
        {
            if (!Active || Pivot == null) return;
            Pivot.position = Eye;
            Pivot.rotation = Quaternion.Euler(Pitch, Yaw, 0f);
        }
    }
}
