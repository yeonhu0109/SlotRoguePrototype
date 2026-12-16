using UnityEngine;
using UnityEngine.InputSystem;

namespace SlotRogue.Game
{
    /// <summary>
    /// 입력 액션 (Input/SlotRogue.inputactions). 키 배치는 에셋에서 바꾼다.
    /// 액션 맵:
    ///   Battle  — Spin(Space: 스핀/정산), Reroll(R), EndTurn(E), Cancel(Esc), Card1~Card8(1~8)
    ///   Ui      — Confirm(Enter), Click(마우스 왼쪽)
    ///   Shop    — Move(WASD/화살표), Look(마우스 이동), Interact(E), Unlock(Esc), Lock(마우스 왼쪽)
    /// 모든 맵은 항상 켜 두고, 어느 맵을 쓸지는 각 모듈이 런 페이즈를 보고 판단한다.
    /// </summary>
    public sealed class GameInput : MonoBehaviour
    {
        [SerializeField] InputActionAsset actions;

        public InputActionAsset Actions => actions;

        void OnEnable() => actions.Enable();
        void OnDisable() => actions.Disable();

        /// <summary>"맵/액션" 이름으로 액션 찾기. 예: Find("Battle/Spin").</summary>
        public InputAction Find(string path) => actions.FindAction(path, true);

        /// <summary>이번 프레임에 눌렸는가.</summary>
        public bool Pressed(string path) => Find(path).WasPressedThisFrame();

        /// <summary>손패 단축키 1~8 중 이번 프레임에 눌린 번호 (0부터). 없으면 -1.</summary>
        public int CardPressed()
        {
            for (int i = 0; i < 8; i++)
                if (Pressed($"Battle/Card{i + 1}")) return i;
            return -1;
        }
    }
}
