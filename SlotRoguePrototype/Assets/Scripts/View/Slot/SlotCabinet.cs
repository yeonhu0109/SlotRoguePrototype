using SlotRogue.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.View
{
    /// <summary>
    /// 2D 픽셀 슬롯 머신 캐비닛. Rig.SlotArea 왼쪽 아래 기준, 좌표는 아트 픽셀 (1 = 캔버스 6단위).
    ///   x 0~79   몸체 (SlotArea 폭 80px), x 80~90 레버 (영역 오른쪽 바깥으로 살짝 나감)
    ///   y 0~20   받침 + 콘솔 + 카드 배출구 (Rig.SlotCardExit)
    ///   y 22~81  릴 창 3×3 (칸 20px), 좌우 기둥에 행 램프
    ///   y 84~95  "JACKPOT" 표지판 + 체이스 전구 + 잭팟 게이지 램프 4개
    /// 그리기 순서: 본체 → 릴 배경 → 심볼(마스크) → 당첨 라인 → 칸 테두리 → 유리 그늘·번쩍임 → 램프 → 레버.
    /// </summary>
    sealed class SlotCabinet
    {
        public const int Width = 91, Height = 96, BodyW = 80;
        public const int WindowX = 8, WindowY = 22, WindowW = 64, WindowH = 60;
        public const int ReelPitch = SlotReel.Pitch + 2;
        public const int RowLampLeftX = 3, RowLampRightX = 74;
        public const int ChaseCount = 18, ChaseY = 92, GaugeY = 87;
        public static readonly int[] GaugeX = { 9, 15, 63, 69 }; // 왼쪽 바깥부터 채움
        public const int LeverPivotX = 85, LeverPivotY = 50;
        const int LeverRest = 26, LeverPull = 20; // 손잡이 높이: 축 위 26px ~ 축 아래 20px
        /// <summary>배출구 슬롯 중심 (SlotArea 중심 기준, 캔버스 단위).</summary>
        public static readonly Vector2 CardExitLocal = new Vector2(0f, -228f);

        public static int RowLampY(int row) => WindowY + (SlotReel.Rows - 1 - row) * SlotReel.Pitch + 8;
        public static int ChaseX(int i) => 4 + i * 4;

        public RectTransform Root { get; }
        public readonly SlotReel[] Reels = new SlotReel[SlotMachine.Reels];
        /// <summary>[row, side] side 0 = 왼쪽, 1 = 오른쪽.</summary>
        public readonly SlotLamp[,] RowLamps = new SlotLamp[SlotMachine.Rows, 2];
        public readonly Image[] WinLines = new Image[SlotMachine.Rows];
        public readonly SlotLamp[] ChaseLamps = new SlotLamp[ChaseCount];
        public readonly SlotLamp[] GaugeLamps = new SlotLamp[Battle.JackpotMax];
        public Image WindowFlash { get; }
        public Image SignFlash { get; }
        public Image DispenserGlow { get; }
        public Image DispenserHalo { get; }
        public Image LeverRod { get; }
        public Image LeverBall { get; }
        /// <summary>레버 클릭 판정 영역 (그래픽 없음).</summary>
        public RectTransform LeverHit { get; }

        public SlotCabinet(RectTransform slotArea, RectTransform cardExit)
        {
            Root = UIFactory.Rect(slotArea, "SlotMachine");
            Root.anchorMin = Root.anchorMax = Root.pivot = Vector2.zero;
            SlotArt.SetRect(Root, 0, 0, Width, Height);

            SlotArt.Px(Root, "Cabinet", SlotArt.Cabinet, 0, 0);
            var back = SlotArt.Layer(Root, "ReelBack");
            var mid = SlotArt.Layer(Root, "ReelSymbols");
            var lines = SlotArt.Layer(Root, "WinLines");
            var front = SlotArt.Layer(Root, "ReelFrames");
            var glass = SlotArt.Layer(Root, "Glass");
            var lamps = SlotArt.Layer(Root, "Lamps");
            var lever = SlotArt.Layer(Root, "Lever");

            for (int reel = 0; reel < SlotMachine.Reels; reel++)
                Reels[reel] = new SlotReel(back, mid, front, $"Reel_{reel}", WindowX + reel * ReelPitch, WindowY, 7919 * (reel + 1));

            // 당첨 라인 (행 중심 2px 막대, 길이는 SetWinLine으로)
            for (int row = 0; row < SlotMachine.Rows; row++)
            {
                WinLines[row] = SlotArt.Block(lines, $"WinLine_{row}", WindowX, LineY(row), WindowW, 2, Color.clear);
                WinLines[row].enabled = false;
            }

            // 유리 그늘 + 번쩍임
            SlotArt.Px(glass, "WindowShade", SlotArt.WindowShade, WindowX, WindowY);
            WindowFlash = SlotArt.Block(glass, "WindowFlash", WindowX, WindowY, WindowW, WindowH, Color.clear);
            WindowFlash.enabled = false;
            SignFlash = SlotArt.Block(glass, "SignFlash", 2, 85, BodyW - 4, 10, Color.clear);
            SignFlash.enabled = false;

            // 배출구 빛 (슬롯 안 + 주변 번짐)
            DispenserHalo = SlotArt.Block(glass, "DispenserHalo", 25, 7, 30, 7, Color.clear);
            DispenserGlow = SlotArt.Block(glass, "DispenserGlow", 27, 9, 26, 3, Color.clear);
            cardExit.anchoredPosition = CardExitLocal;

            // 램프
            var rowOff = new Color(0.22f, 0.08f, 0.06f);
            for (int row = 0; row < SlotMachine.Rows; row++)
            {
                RowLamps[row, 0] = new SlotLamp(lamps, $"RowLamp_{row}_0", RowLampLeftX, RowLampY(row), rowOff, 0.85f);
                RowLamps[row, 1] = new SlotLamp(lamps, $"RowLamp_{row}_1", RowLampRightX, RowLampY(row), rowOff, 0.85f);
            }
            for (int i = 0; i < GaugeLamps.Length && i < GaugeX.Length; i++)
                GaugeLamps[i] = new SlotLamp(lamps, $"GaugeLamp_{i}", GaugeX[i], GaugeY, new Color(0.16f, 0.07f, 0.04f), 0.75f);
            for (int i = 0; i < ChaseCount; i++)
                ChaseLamps[i] = new SlotLamp(lamps, $"Chase_{i}", ChaseX(i), ChaseY, new Color(0.25f, 0.16f, 0.08f), 0.5f);

            // 레버: 막대(2px) + 축 허브 + 손잡이 공
            LeverRod = SlotArt.Block(lever, "LeverRod", LeverPivotX - 1, LeverPivotY, 2, LeverRest, new Color(0.72f, 0.72f, 0.76f));
            SlotArt.Px(lever, "LeverHub", SlotArt.Hub, LeverPivotX - 3, LeverPivotY - 2);
            LeverBall = SlotArt.Px(lever, "LeverBall", SlotArt.Knob, LeverPivotX - 4, LeverPivotY + LeverRest - 3);
            LeverHit = UIFactory.Rect(lever, "LeverHit");
            LeverHit.anchorMin = LeverHit.anchorMax = LeverHit.pivot = Vector2.zero;
            SlotArt.SetRect(LeverHit, BodyW, LeverPivotY - LeverPull - 4, Width - BodyW, LeverRest + LeverPull + 8);
            SetLever(0f);
        }

        public static int LineY(int row) => WindowY + (SlotReel.Rows - 1 - row) * SlotReel.Pitch + 9;

        /// <summary>당첨 라인 막대를 grow(0~1) 길이로 (가운데 기준, 정수 픽셀).</summary>
        public void SetWinLine(int row, float grow, Color color)
        {
            int w = Mathf.Clamp(Mathf.RoundToInt(grow * WindowW), 0, WindowW);
            var line = WinLines[row];
            line.enabled = w > 0;
            line.color = color;
            SlotArt.SetRect(line.rectTransform, WindowX + (WindowW - w) / 2, LineY(row), w, 2);
        }

        /// <summary>레버 당김 정도 pull (0 = 서 있음, 1 = 끝까지 내림, 음수 = 반동으로 살짝 위).</summary>
        public void SetLever(float pull)
        {
            int knobY = LeverPivotY + Mathf.RoundToInt(Mathf.LerpUnclamped(LeverRest, -LeverPull, pull));
            int y0 = Mathf.Min(LeverPivotY, knobY), h = Mathf.Abs(knobY - LeverPivotY);
            LeverRod.enabled = h > 0;
            SlotArt.SetRect(LeverRod.rectTransform, LeverPivotX - 1, y0, 2, Mathf.Max(h, 1));
            LeverBall.rectTransform.anchoredPosition = new Vector2((LeverPivotX - 4) * SceneRig.PixelScale, (knobY - 3) * SceneRig.PixelScale);
        }
    }
}
