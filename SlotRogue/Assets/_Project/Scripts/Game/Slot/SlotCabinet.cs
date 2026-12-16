using SlotRogue.Core;
using UnityEngine;

namespace SlotRogue.Game
{
    /// <summary>
    /// 3D 슬롯 머신 프리팹(Prefabs/Slot/SlotMachine) 루트의 부품 참조 모음. 동작은 <see cref="SlotModule"/>이 한다.
    /// 프리팹 구조 (루트 배율 1.3, 정면 = -z):
    ///   Visual      — 그레이박스 몸체·릴 하우징 프레임·표지판 상자·배출구 판·레버 받침 (아트로 통째 교체 가능)
    ///   ReelWindow  — 릴 창 (하우징과 같은 위치·14° 기울기): Reel0~2, 당첨 라인, 행 램프, 창 번쩍임
    ///   Sign        — JACKPOT 표지판 글자면, 잭팟 게이지 램프 4개, 체이스 전구
    ///   Lever       — 레버 회전축 (클릭 = 스핀, BoxCollider)
    ///   CardExit    — 카드 배출구 입구 (Stage.SlotCardExit가 따라감)
    ///   FxWindow / FxSign — 글자 연출 위치 ("꽝", "JACKPOT!")
    ///   Collision   — 1인칭 이동용 몸체 충돌 상자 (레버 콜라이더와 겹치지 않음)
    /// </summary>
    public sealed class SlotCabinet : MonoBehaviour
    {
        [Header("릴")]
        [SerializeField] SlotReel[] reels = new SlotReel[SlotMachine.Reels];
        [Tooltip("행 램프 [row*2 + side] (side 0 = 왼쪽, 1 = 오른쪽)")]
        [SerializeField] SlotLamp[] rowLamps = new SlotLamp[SlotMachine.Rows * 2];
        [Tooltip("행별 당첨 라인 (기본 크기 1.26 × 0.05)")]
        [SerializeField] Renderer[] winLines = new Renderer[SlotMachine.Rows];
        [SerializeField] Renderer windowFlash;
        [SerializeField] Light windowLight;

        [Header("표지판")]
        [SerializeField] SlotLamp[] chaseLamps = new SlotLamp[0];
        [SerializeField] SlotLamp[] gaugeLamps = new SlotLamp[Battle.JackpotMax];
        [SerializeField] Renderer signFace;
        [SerializeField] Light signLight;

        [Header("배출구")]
        [SerializeField] Transform cardExit;
        [SerializeField] Renderer dispenserGlow;
        [SerializeField] Renderer dispenserHalo;

        [Header("레버")]
        [SerializeField] Transform lever;
        [SerializeField] Collider leverCollider;
        [SerializeField] Renderer leverBall;

        [Header("글자 연출 위치")]
        [SerializeField] Transform fxWindow;
        [SerializeField] Transform fxSign;

        public SlotReel[] Reels => reels;
        public SlotLamp RowLamp(int row, int side) => rowLamps[row * 2 + side];
        public Renderer[] WinLines => winLines;
        public Renderer WindowFlash => windowFlash;
        public Light WindowLight => windowLight;
        public SlotLamp[] ChaseLamps => chaseLamps;
        public SlotLamp[] GaugeLamps => gaugeLamps;
        public Renderer SignFace => signFace;
        public Light SignLight => signLight;
        public Transform CardExit => cardExit;
        public Renderer DispenserGlow => dispenserGlow;
        public Renderer DispenserHalo => dispenserHalo;
        public Transform Lever => lever;
        public Collider LeverCollider => leverCollider;
        public Renderer LeverBall => leverBall;
        public Transform FxWindow => fxWindow;
        public Transform FxSign => fxSign;
    }
}
