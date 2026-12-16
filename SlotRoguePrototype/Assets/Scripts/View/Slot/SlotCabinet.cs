using SlotRogue.Core;
using UnityEngine;

namespace SlotRogue.View
{
    /// <summary>
    /// 3D 슬롯 머신 캐비닛 (Root 로컬 좌표, 정면 = -z). Root는 SlotAnchor 밑에서 <see cref="Scale"/>배로 키운다
    /// (320×180 화면에서 좌석 카메라로 3×3 심볼이 읽히도록). 표면은 픽셀 텍스처(버건디 판넬·놋쇠).
    ///   y 0.00~0.44  하단 콘솔 + 카드 배출구 (CardExitLocal)
    ///   y 0.44~1.36  뒤로 14° 기울어진 릴 하우징 (릴 창 3개, 행 램프, 유리)
    ///   y 1.29~1.51  "JACKPOT" 표지판 + 체이스 전구 + 잭팟 게이지 램프 4개
    ///   x +0.93      레버 (클릭 = 스핀)
    /// 몸체 충돌(1인칭 이동용) BoxCollider는 레버 콜라이더와 다른 오브젝트("Collision")에 둔다.
    /// </summary>
    sealed class SlotCabinet
    {
        /// <summary>캐비닛 전체 배율 (SlotAnchor 기준).</summary>
        public const float Scale = 1.3f;
        public const float HousingTilt = 14f;
        public static readonly Vector3 HousingPos = new Vector3(0f, 0.86f, -0.17f);
        const float OpeningHalfW = 0.63f, OpeningHalfH = 0.4f, FrontZ = -0.16f;
        const float ReelSpacing = 0.42f;
        const float AxisZ = -0.13f + SlotReel.Radius; // 가운데 행 면이 z=-0.13에 오도록

        /// <summary>카드 배출구 입구 (SlotAnchor 로컬). 손패가 카드를 날려 보낼 시작점.</summary>
        public static readonly Vector3 CardExitLocal = new Vector3(0f, 0.36f, -0.45f);
        /// <summary>릴 창 앞 / 표지판 앞 (SlotAnchor 로컬, 배율 반영). 글자 연출 위치.</summary>
        public static Vector3 WindowCenterLocal => new Vector3(0f, 0.86f, -0.45f) * Scale;
        public static Vector3 SignCenterLocal => new Vector3(0f, 1.4f, -0.2f) * Scale;

        public Transform Root { get; }
        public Transform Housing { get; }
        /// <summary>카드 배출구 입구 Transform (Rig.SlotCardExit을 여기에 Follow).</summary>
        public Transform CardExit { get; private set; }
        public readonly SlotReel[] Reels = new SlotReel[SlotMachine.Reels];
        /// <summary>[row, side] side 0 = 왼쪽, 1 = 오른쪽.</summary>
        public readonly SlotLamp[,] RowLamps = new SlotLamp[SlotMachine.Rows, 2];
        public readonly Renderer[] WinLines = new Renderer[SlotMachine.Rows];
        public SlotLamp[] ChaseLamps { get; private set; }
        public readonly SlotLamp[] GaugeLamps = new SlotLamp[Battle.JackpotMax];
        public Renderer WindowFlash { get; private set; }
        public Renderer DispenserGlow { get; private set; }
        public Renderer DispenserHalo { get; private set; }
        public Renderer SignFace { get; private set; }
        public Light SignLight { get; private set; }
        public Light WindowLight { get; private set; }
        public Transform LeverPivot { get; private set; }
        public Collider LeverCollider { get; private set; }
        public Renderer LeverBall { get; private set; }

        readonly Vector3 cameraPos;

        public SlotCabinet(Transform anchor, Vector3 cameraPos)
        {
            this.cameraPos = cameraPos;
            Root = new GameObject("SlotMachine").transform;
            Root.SetParent(anchor, false);
            Root.localScale = Vector3.one * Scale;

            var body = SlotArt.Pixel("body", () => SlotArt.PanelTexture("SlotBody",
                new Color(0.5f, 0.06f, 0.085f), new Color(0.3f, 0.03f, 0.05f), new Color(0.72f, 0.16f, 0.17f)), new Vector2(2f, 2f), 0.3f);
            var bodyDark = SlotArt.Pixel("bodyDark", () => SlotArt.PanelTexture("SlotBodyDark",
                new Color(0.17f, 0.025f, 0.035f), new Color(0.09f, 0.012f, 0.018f), new Color(0.3f, 0.06f, 0.07f)), Vector2.one, 0.25f);
            var frame = SlotArt.Pixel("frame", () => SlotArt.PanelTexture("SlotFrame",
                new Color(0.07f, 0.06f, 0.065f), new Color(0.03f, 0.025f, 0.03f), new Color(0.14f, 0.12f, 0.12f)), Vector2.one, 0.3f);
            var brass = SlotArt.Pixel("brass", SlotArt.BrassTexture, Vector2.one, 0.5f, 0.4f);
            var interior = SlotArt.Lit("interior", new Color(0.015f, 0.012f, 0.014f), 0f, 0.1f);

            BuildBody(body, bodyDark, brass);
            Housing = BuildHousing(body, frame, brass, interior);
            BuildSign(bodyDark, brass);
            BuildDispenser(brass);
            BuildLever(frame, brass);
            BuildLights();
            BuildCollision();
        }

        /// <summary>1인칭 이동 시 몸으로 부딪히는 충돌 상자. 레버(+x 0.93) 콜라이더와 겹치지 않게 폭을 맞춘다.</summary>
        void BuildCollision()
        {
            var go = new GameObject("Collision");
            go.transform.SetParent(Root, false);
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.76f, -0.02f);
            box.size = new Vector3(1.66f, 1.52f, 0.9f);
        }

        void BuildBody(Material body, Material bodyDark, Material brass)
        {
            SlotArt.Box(Root, "Plinth", new Vector3(0f, 0.03f, -0.02f), new Vector3(1.7f, 0.06f, 0.9f), bodyDark);
            SlotArt.Box(Root, "Body", new Vector3(0f, 0.68f, 0.18f), new Vector3(1.62f, 1.36f, 0.5f), body);
            SlotArt.Box(Root, "Console", new Vector3(0f, 0.25f, -0.24f), new Vector3(1.62f, 0.38f, 0.36f), body);
            // 콘솔 앞면 장식: 어두운 패널 + 놋쇠 띠
            SlotArt.Box(Root, "ConsolePanel", new Vector3(0f, 0.27f, -0.425f), new Vector3(1.4f, 0.26f, 0.012f), bodyDark);
            SlotArt.Box(Root, "ConsoleTrimTop", new Vector3(0f, 0.43f, -0.425f), new Vector3(1.64f, 0.022f, 0.03f), brass);
            SlotArt.Box(Root, "ConsoleTrimLow", new Vector3(0f, 0.08f, -0.425f), new Vector3(1.64f, 0.02f, 0.03f), brass);
            // 몸체 세로 모서리 놋쇠
            for (int s = -1; s <= 1; s += 2)
            {
                SlotArt.Box(Root, "EdgeTrim", new Vector3(s * 0.815f, 0.68f, -0.07f), new Vector3(0.02f, 1.3f, 0.02f), brass);
                SlotArt.Box(Root, "ConsoleEdge", new Vector3(s * 0.815f, 0.25f, -0.42f), new Vector3(0.022f, 0.38f, 0.022f), brass);
            }
        }

        Transform BuildHousing(Material shell, Material frame, Material brass, Material interior)
        {
            var h = new GameObject("ReelHousing").transform;
            h.SetParent(Root, false);
            h.localPosition = HousingPos;
            h.localRotation = Quaternion.Euler(HousingTilt, 0f, 0f);

            // 프레임: 깊은 상자로 만들어 창 밖으로 벗어난 릴 면을 가린다
            const float depth = 0.76f, zc = FrontZ + depth * 0.5f;
            float barH = 0.075f, stileW = 0.15f;
            float outerW = (OpeningHalfW + stileW) * 2f;
            SlotArt.Box(h, "FrameTop", new Vector3(0f, OpeningHalfH + barH * 0.5f, zc), new Vector3(outerW, barH, depth), shell);
            SlotArt.Box(h, "FrameBottom", new Vector3(0f, -OpeningHalfH - barH * 0.5f, zc), new Vector3(outerW, barH, depth), shell);
            for (int s = -1; s <= 1; s += 2)
                SlotArt.Box(h, "Stile", new Vector3(s * (OpeningHalfW + stileW * 0.5f), 0f, zc), new Vector3(stileW, OpeningHalfH * 2f, depth), shell);
            SlotArt.Box(h, "Backplate", new Vector3(0f, 0f, FrontZ + depth - 0.01f), new Vector3(OpeningHalfW * 2f, OpeningHalfH * 2f, 0.02f), interior);

            // 창 테두리 놋쇠
            float tz = FrontZ - 0.008f;
            SlotArt.Box(h, "TrimTop", new Vector3(0f, OpeningHalfH + 0.012f, tz), new Vector3(OpeningHalfW * 2f + 0.05f, 0.024f, 0.02f), brass);
            SlotArt.Box(h, "TrimBottom", new Vector3(0f, -OpeningHalfH - 0.012f, tz), new Vector3(OpeningHalfW * 2f + 0.05f, 0.024f, 0.02f), brass);
            for (int s = -1; s <= 1; s += 2)
                SlotArt.Box(h, "TrimSide", new Vector3(s * (OpeningHalfW + 0.012f), 0f, tz), new Vector3(0.024f, OpeningHalfH * 2f + 0.05f, 0.02f), brass);
            // 하우징 바깥 테두리 놋쇠
            float ow = OpeningHalfW + stileW, oh = OpeningHalfH + barH;
            SlotArt.Box(h, "OuterTop", new Vector3(0f, oh, FrontZ), new Vector3(ow * 2f + 0.02f, 0.018f, 0.03f), brass);
            SlotArt.Box(h, "OuterBottom", new Vector3(0f, -oh, FrontZ), new Vector3(ow * 2f + 0.02f, 0.018f, 0.03f), brass);
            for (int s = -1; s <= 1; s += 2)
                SlotArt.Box(h, "OuterSide", new Vector3(s * ow, 0f, FrontZ), new Vector3(0.018f, oh * 2f, 0.03f), brass);

            // 릴 사이 칸막이
            for (int s = -1; s <= 1; s += 2)
                SlotArt.Box(h, "Divider", new Vector3(s * ReelSpacing * 0.5f, 0f, FrontZ + 0.2f), new Vector3(0.04f, OpeningHalfH * 2f, 0.4f), frame);
            for (int s = -1; s <= 1; s += 2)
                SlotArt.Box(h, "DividerTrim", new Vector3(s * ReelSpacing * 0.5f, 0f, FrontZ - 0.004f), new Vector3(0.012f, OpeningHalfH * 2f, 0.01f), brass);

            // 릴
            for (int reel = 0; reel < SlotMachine.Reels; reel++)
                Reels[reel] = new SlotReel(h, $"Reel_{reel}", new Vector3((reel - 1) * ReelSpacing, 0f, AxisZ), 7919 * (reel + 1));

            // 당첨 라인 (행 중심, 면보다 살짝 앞)
            for (int row = 0; row < SlotMachine.Rows; row++)
            {
                float a = SlotReel.RowAngles[row] * Mathf.Deg2Rad;
                float r = SlotReel.Radius + 0.05f;
                var pos = new Vector3(0f, Mathf.Sin(a) * r, AxisZ - Mathf.Cos(a) * r);
                WinLines[row] = SlotArt.Quad(h, $"WinLine_{row}", pos, new Vector2(OpeningHalfW * 2f, 0.05f), SlotArt.Line,
                    new Vector3(SlotReel.RowAngles[row], 0f, 0f));
                WinLines[row].enabled = false;
            }

            // 유리 + 번쩍임
            SlotArt.Quad(h, "Glass", new Vector3(0f, 0f, FrontZ + 0.002f), new Vector2(OpeningHalfW * 2f, OpeningHalfH * 2f), SlotArt.Glass);
            WindowFlash = SlotArt.Quad(h, "WindowFlash", new Vector3(0f, 0f, FrontZ - 0.01f), new Vector2(OpeningHalfW * 3.2f, OpeningHalfH * 3.4f), SlotArt.Flash);
            WindowFlash.enabled = false;

            // 행 램프 (좌우 기둥)
            for (int row = 0; row < SlotMachine.Rows; row++)
            {
                float y = Mathf.Sin(SlotReel.RowAngles[row] * Mathf.Deg2Rad) * SlotReel.Radius * 0.97f;
                for (int side = 0; side < 2; side++)
                {
                    float x = (side == 0 ? -1f : 1f) * (OpeningHalfW + stileW * 0.5f);
                    SlotArt.Prim(PrimitiveType.Cylinder, h, "LampSocket", new Vector3(x, y, FrontZ - 0.004f), new Vector3(0.07f, 0.006f, 0.07f), brass, new Vector3(90f, 0f, 0f));
                    RowLamps[row, side] = new SlotLamp(h, $"RowLamp_{row}_{side}", new Vector3(x, y, FrontZ - 0.02f), 0.05f,
                        new Color(0.22f, 0.08f, 0.06f), cameraPos, 5.5f, 0.85f);
                }
            }
            return h;
        }

        void BuildSign(Material bodyDark, Material brass)
        {
            var sign = new GameObject("Sign").transform;
            sign.SetParent(Root, false);
            sign.localPosition = new Vector3(0f, 1.4f, -0.03f);
            SlotArt.Box(sign, "SignBox", Vector3.zero, new Vector3(1.58f, 0.22f, 0.14f), bodyDark);
            SlotArt.Box(sign, "SignTrimTop", new Vector3(0f, 0.11f, -0.07f), new Vector3(1.6f, 0.016f, 0.02f), brass);
            SlotArt.Box(sign, "SignTrimBottom", new Vector3(0f, -0.11f, -0.07f), new Vector3(1.6f, 0.016f, 0.02f), brass);
            SignFace = SlotArt.Quad(sign, "SignFace", new Vector3(0f, -0.005f, -0.073f), new Vector2(0.88f, 0.196f), SlotArt.Sign);

            // 잭팟 게이지: 좌 2개 + 우 2개 (왼쪽 바깥부터 채움)
            float[] gx = { -0.66f, -0.53f, 0.53f, 0.66f };
            for (int i = 0; i < GaugeLamps.Length && i < gx.Length; i++)
            {
                SlotArt.Prim(PrimitiveType.Cylinder, sign, "GaugeSocket", new Vector3(gx[i], -0.005f, -0.072f), new Vector3(0.085f, 0.006f, 0.085f), brass, new Vector3(90f, 0f, 0f));
                GaugeLamps[i] = new SlotLamp(sign, $"GaugeLamp_{i}", new Vector3(gx[i], -0.005f, -0.085f), 0.065f,
                    new Color(0.16f, 0.07f, 0.04f), cameraPos, 4.5f, 0.75f);
            }

            // 체이스 전구 (표지판 윗변)
            const int count = 17;
            ChaseLamps = new SlotLamp[count];
            for (int i = 0; i < count; i++)
            {
                float x = Mathf.Lerp(-0.76f, 0.76f, i / (float)(count - 1));
                ChaseLamps[i] = new SlotLamp(sign, $"Chase_{i}", new Vector3(x, 0.118f, -0.06f), 0.03f,
                    new Color(0.25f, 0.16f, 0.08f), cameraPos, 4f, 0.55f);
            }
        }

        void BuildDispenser(Material brass)
        {
            var slotMat = SlotArt.Lit("slotHole", new Color(0.01f, 0.008f, 0.008f), 0f, 0.05f);
            Vector3 c = CardExitLocal;
            CardExit = new GameObject("CardExit").transform;
            CardExit.SetParent(Root, false);
            CardExit.localPosition = c;
            SlotArt.Box(Root, "DispenserPlate", new Vector3(c.x, c.y, -0.428f), new Vector3(0.5f, 0.1f, 0.016f), brass);
            SlotArt.Box(Root, "DispenserSlot", new Vector3(c.x, c.y, -0.437f), new Vector3(0.4f, 0.034f, 0.01f), slotMat);
            SlotArt.Box(Root, "DispenserLip", new Vector3(c.x, c.y - 0.045f, -0.45f), new Vector3(0.46f, 0.012f, 0.045f), brass);
            DispenserGlow = SlotArt.Quad(Root, "DispenserGlow", new Vector3(c.x, c.y, -0.443f), new Vector2(0.38f, 0.022f), SlotArt.Unlit);
            DispenserHalo = SlotArt.Billboard(Root, "DispenserHalo", new Vector3(c.x, c.y, -0.443f), 0.5f, SlotArt.LampGlow, cameraPos, 0.05f);
            DispenserHalo.transform.localScale = new Vector3(0.62f, 0.2f, 1f);
        }

        void BuildLever(Material frame, Material brass)
        {
            var chrome = SlotArt.Lit("chrome", new Color(0.72f, 0.72f, 0.76f), 0.6f, 0.8f);
            var red = SlotArt.Lit("leverBall", new Color(0.7f, 0.04f, 0.05f), 0.1f, 0.85f);

            SlotArt.Box(Root, "LeverMount", new Vector3(0.855f, 0.62f, 0.06f), new Vector3(0.08f, 0.24f, 0.22f), frame);
            SlotArt.Prim(PrimitiveType.Cylinder, Root, "LeverHub", new Vector3(0.9f, 0.62f, 0.06f), new Vector3(0.1f, 0.025f, 0.1f), brass, new Vector3(0f, 0f, 90f));

            LeverPivot = new GameObject("LeverPivot").transform;
            LeverPivot.SetParent(Root, false);
            LeverPivot.localPosition = new Vector3(0.93f, 0.62f, 0.06f);
            const float len = 0.5f;
            SlotArt.Prim(PrimitiveType.Cylinder, LeverPivot, "LeverRod", new Vector3(0f, len * 0.5f, 0f), new Vector3(0.045f, len * 0.5f, 0.045f), chrome);
            LeverBall = SlotArt.Prim(PrimitiveType.Sphere, LeverPivot, "LeverBall", new Vector3(0f, len + 0.04f, 0f), Vector3.one * 0.14f, red).GetComponent<Renderer>();
            var box = LeverPivot.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, len * 0.6f, 0f);
            box.size = new Vector3(0.2f, len + 0.2f, 0.2f);
            LeverCollider = box;
        }

        void BuildLights()
        {
            SignLight = MakeLight("SignLight", new Vector3(0f, 1.42f, -0.5f), new Color(1f, 0.42f, 0.25f), 0.9f, 1.3f);
            WindowLight = MakeLight("WindowLight", new Vector3(0f, 0.8f, -0.75f), new Color(1f, 0.78f, 0.5f), 0.5f, 1.4f);
        }

        Light MakeLight(string name, Vector3 pos, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Root, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range * Scale; // 조명 범위는 Transform 배율을 따르지 않는다
            l.shadows = LightShadows.None;
            return l;
        }
    }
}
