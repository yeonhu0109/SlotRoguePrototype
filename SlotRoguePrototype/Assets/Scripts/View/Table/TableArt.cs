using UnityEngine;

namespace SlotRogue.View
{
    /// <summary>
    /// 테이블 모듈 전용 픽셀 그림 (PixelCanvas로 한 번 그려서 캐시).
    /// 좌표는 아트 픽셀, (0,0) = 왼쪽 아래. 1아트픽셀 = 캔버스 6단위.
    /// </summary>
    public static class TableArt
    {
        public const int ScreenW = 320, ScreenH = 180;
        /// <summary>테이블 윗변 (아트 픽셀). 캔버스 y=612.</summary>
        public const int TableTop = 102;
        /// <summary>딜러 머리 위 조명 중심 x (아트 픽셀). 캔버스 x=960.</summary>
        const int LightX = 160;

        static Sprite background, table, dealerFallback, barrier, burn, eye;

        // ── 팔레트 ──
        static readonly Color Void = new Color(0.03f, 0.025f, 0.03f);
        static readonly Color WallDark = new Color(0.07f, 0.035f, 0.04f);
        static readonly Color WallRed = new Color(0.2f, 0.05f, 0.06f);
        static readonly Color Panel = new Color(0.11f, 0.045f, 0.05f);
        static readonly Color PanelEdge = new Color(0.16f, 0.07f, 0.06f);
        static readonly Color PillarC = new Color(0.045f, 0.04f, 0.045f);
        static readonly Color PillarHi = new Color(0.09f, 0.08f, 0.085f);
        static readonly Color Teal = new Color(0.2f, 0.85f, 0.8f);
        static readonly Color NeonRed = new Color(1f, 0.2f, 0.25f);
        static readonly Color Warm = new Color(1f, 0.82f, 0.55f);
        static readonly Color FeltC = new Color(0.05f, 0.24f, 0.17f);
        static readonly Color FeltDarkC = new Color(0.02f, 0.11f, 0.08f);
        static readonly Color FeltLight = new Color(0.1f, 0.36f, 0.25f);
        static readonly Color Wood = new Color(0.3f, 0.13f, 0.07f);
        static readonly Color WoodDark = new Color(0.16f, 0.06f, 0.035f);
        static readonly Color WoodHi = new Color(0.45f, 0.22f, 0.11f);
        static readonly Color BrassC = new Color(0.85f, 0.65f, 0.28f);
        static readonly Color BrassHi = new Color(1f, 0.88f, 0.55f);
        static readonly Color BrassDark = new Color(0.45f, 0.3f, 0.12f);

        static Color A(Color c, float a) => new Color(c.r, c.g, c.b, a);

        // ───────────── 배경 (320×180, 화면 전체) ─────────────

        public static Sprite Background
        {
            get
            {
                if (background != null) return background;
                var pc = new PixelCanvas(ScreenW, ScreenH);
                pc.Clear(Void);

                // 벽: 위로 갈수록 어둠, 가운데(조명 쪽)만 붉은 기
                pc.Rect(0, 40, ScreenW, 140, WallDark);
                pc.DitherGradientV(0, 40, ScreenW, 140, Void, 0.1f, 0.95f);
                for (int x = 0; x < ScreenW; x++)
                {
                    float d = Mathf.Abs(x - LightX) / 160f;
                    float glow = Mathf.Clamp01(1f - d * 1.6f);
                    for (int y = 70; y < 150; y++)
                        if (glow * (1f - Mathf.Abs(y - 110) / 45f) * 0.9f > PixelCanvas.Bayer(x, y)) pc.Set(x, y, WallRed);
                }

                // 벽 패널 (세로 판자 줄눈) + 허리 몰딩
                for (int x = 6; x < ScreenW; x += 22)
                {
                    pc.VLine(x, 40, 150, A(PanelEdge, 0.5f));
                    pc.VLine(x + 1, 40, 150, A(Void, 0.5f));
                }
                pc.Rect(0, 86, ScreenW, 2, A(PanelEdge, 0.8f));
                pc.HLine(0, ScreenW - 1, 85, A(Void, 0.8f));
                pc.Rect(0, 40, ScreenW, 46, A(Panel, 0.35f));

                // 어둠 속 기둥 두 개 (딜러 양옆 뒤)
                Pillar(pc, 96, 14);
                Pillar(pc, 212, 14);

                // 먼 테이블들의 희미한 빛 웅덩이
                LightPool(pc, 40, 60, 26, Warm, 0.18f);
                LightPool(pc, 285, 66, 22, Warm, 0.16f);
                LightPool(pc, 250, 112, 12, Teal, 0.12f);
                LightPool(pc, 70, 130, 10, NeonRed, 0.12f);
                HangingLamp(pc, 40, 168, 120);
                HangingLamp(pc, 285, 166, 122);

                // 네온 사인 (오른쪽 벽): 청록 테두리 + 붉은 하트·다이아
                NeonSign(pc, 236, 122);

                // 머리 위 전등 + 딜러를 비추는 빛기둥
                pc.Rect(LightX - 1, 170, 3, 10, new Color(0.08f, 0.07f, 0.06f));
                pc.Rect(LightX - 9, 164, 19, 6, new Color(0.12f, 0.1f, 0.08f));
                pc.HLine(LightX - 10, LightX + 10, 163, new Color(0.2f, 0.16f, 0.1f));
                pc.HLine(LightX - 6, LightX + 6, 162, Warm);
                for (int y = 60; y < 162; y++)
                {
                    float t = (162 - y) / 102f;                 // 0(전등) → 1(테이블)
                    int half = Mathf.RoundToInt(6 + t * 46);
                    for (int x = LightX - half; x <= LightX + half; x++)
                    {
                        float edge = 1f - Mathf.Abs(x - LightX) / (float)half;
                        float d = Mathf.Lerp(0.55f, 0.18f, t) * Mathf.Clamp01(edge * 2.2f);
                        if (d > PixelCanvas.Bayer(x, y)) pc.Set(x, y, A(Warm, 0.22f));
                    }
                }

                // 먼지 몇 점
                var rng = new System.Random(7);
                for (int i = 0; i < 26; i++)
                {
                    int y = rng.Next(105, 160), spread = 6 + (162 - y) * 46 / 102;
                    pc.Set(LightX + rng.Next(-spread, spread), y, A(Warm, 0.55f));
                }

                background = pc.ToSprite("TableBackground");
                return background;
            }
        }

        static void Pillar(PixelCanvas pc, int x, int w)
        {
            pc.Rect(x, 40, w, 140, PillarC);
            pc.VLine(x + 1, 40, 179, PillarHi);
            pc.VLine(x + w - 1, 40, 179, Void);
            pc.Rect(x - 2, 150, w + 4, 4, PillarHi);
            pc.Rect(x - 2, 40, w + 4, 6, PillarHi);
            pc.DitherGradientV(x, 40, w, 140, Void, 0f, 0.8f);
        }

        static void LightPool(PixelCanvas pc, int cx, int cy, int r, Color c, float strength)
        {
            for (int y = cy - r; y <= cy + r; y++)
            for (int x = cx - r * 2; x <= cx + r * 2; x++)
            {
                float dx = (x - cx) / (r * 2f), dy = (y - cy) / (float)r;
                float d = 1f - Mathf.Sqrt(dx * dx + dy * dy);
                if (d > 0f && d * strength * 2f > PixelCanvas.Bayer(x, y)) pc.Set(x, y, A(c, 0.5f));
            }
        }

        static void HangingLamp(PixelCanvas pc, int x, int top, int bulbY)
        {
            pc.VLine(x, bulbY + 3, top, new Color(0.08f, 0.07f, 0.07f));
            pc.Rect(x - 4, bulbY + 1, 9, 2, new Color(0.1f, 0.08f, 0.07f));
            pc.HLine(x - 2, x + 2, bulbY, Warm);
        }

        static void NeonSign(PixelCanvas pc, int x, int y)
        {
            const int w = 52, h = 20;
            pc.Rect(x - 1, y - 1, w + 2, h + 2, A(Teal, 0.12f));
            pc.Frame(x, y, w, h, Teal);
            pc.Frame(x + 2, y + 2, w - 4, h - 4, A(Teal, 0.35f));
            Heart(pc, x + 9, y + 6, NeonRed);
            Diamond(pc, x + 26, y + 10, NeonRed);
            Heart(pc, x + 37, y + 6, NeonRed);
            pc.Dither(x - 3, y - 8, w + 6, 6, A(Teal, 0.3f), 0.25f);   // 아래 벽에 번진 빛
        }

        static void Heart(PixelCanvas pc, int x, int y, Color c)
        {
            string[] rows = { ".X.X.", "XXXXX", "XXXXX", ".XXX.", "..X.." };
            for (int j = 0; j < rows.Length; j++)
            for (int i = 0; i < 5; i++)
                if (rows[j][i] == 'X') pc.Set(x + i, y + rows.Length - 1 - j, c);
        }

        static void Diamond(PixelCanvas pc, int cx, int cy, Color c)
        {
            for (int j = -4; j <= 4; j++)
            {
                int half = 3 - Mathf.Abs(j) * 3 / 4;
                pc.HLine(cx - half, cx + half, cy + j, c);
            }
        }

        // ───────────── 테이블 (320×102, TableArea 전체) ─────────────

        public static Sprite Table
        {
            get
            {
                if (table != null) return table;
                var pc = new PixelCanvas(ScreenW, TableTop);

                // 펠트: 앞(아래)으로 갈수록 어두운 그라데이션
                pc.Rect(0, 0, ScreenW, 96, FeltC);
                pc.DitherGradientV(0, 0, ScreenW, 96, FeltDarkC, 0.9f, 0.05f);
                // 조명이 닿는 가운데 밝은 타원
                for (int y = 20; y < 96; y++)
                for (int x = 80; x < 240; x++)
                {
                    float dx = (x - LightX) / 80f, dy = (y - 70) / 34f;
                    float d = 1f - (dx * dx + dy * dy);
                    if (d > 0f && d * 0.6f > PixelCanvas.Bayer(x, y)) pc.Set(x, y, FeltLight);
                }
                // 펠트 질감 점
                var rng = new System.Random(3);
                for (int i = 0; i < 260; i++) pc.Set(rng.Next(ScreenW), rng.Next(96), A(FeltDarkC, 0.6f));

                // 놋쇠빛 장식선: 판돈 원과 플레이어 베팅 원
                Ring(pc, 210, 56, 17, 7, A(BrassC, 0.45f));
                Ring(pc, 160, 26, 19, 8, A(BrassC, 0.45f));
                pc.HLine(118, 202, 88, A(BrassC, 0.3f));                   // 딜러 앞 트레이 선
                Diamond(pc, 110, 88, A(BrassC, 0.4f));
                Diamond(pc, 210, 88, A(BrassC, 0.4f));

                // 레일: 펠트 쪽 놋쇠 띠 + 나무/가죽 쿠션
                pc.HLine(0, ScreenW - 1, 96, BrassDark);
                pc.HLine(0, ScreenW - 1, 97, BrassC);
                pc.Rect(0, 98, ScreenW, 3, Wood);
                pc.HLine(0, ScreenW - 1, 100, WoodHi);
                pc.HLine(0, ScreenW - 1, 101, WoodDark);
                for (int x = 0; x < ScreenW; x += 9) pc.Set(x, 99, WoodDark);   // 나뭇결
                for (int x = 120; x < 200; x++)                                // 조명 받은 하이라이트
                    if (1f - Mathf.Abs(x - LightX) / 40f > PixelCanvas.Bayer(x, 97)) pc.Set(x, 97, BrassHi);

                table = pc.ToSprite("TableFelt");
                return table;
            }
        }

        static void Ring(PixelCanvas pc, int cx, int cy, int rx, int ry, Color c)
        {
            int steps = (rx + ry) * 6;
            Vector2Int last = new Vector2Int(int.MinValue, 0);
            for (int i = 0; i < steps; i++)
            {
                float a = i * Mathf.PI * 2f / steps;
                var p = new Vector2Int(cx + Mathf.RoundToInt(Mathf.Cos(a) * rx), cy + Mathf.RoundToInt(Mathf.Sin(a) * ry));
                if (p == last) continue;
                pc.Set(p.x, p.y, c);
                last = p;
            }
        }

        // ───────────── 딜러 보조 그림 ─────────────

        /// <summary>외부 아트가 없을 때의 딜러 실루엣 (30×39, 기본 프레임과 같은 비율·눈 위치).</summary>
        public static Sprite DealerFallback
        {
            get
            {
                if (dealerFallback != null) return dealerFallback;
                var pc = new PixelCanvas(PixelArt.DealerWidth, PixelArt.DealerHeight);
                var suit = new Color(0.05f, 0.05f, 0.06f);
                var skin = new Color(0.9f, 0.68f, 0.45f);
                var shirt = new Color(0.92f, 0.9f, 0.86f);
                // 몸통 (어깨 → 아래로)
                pc.Rect(0, 0, 29, 15, suit);
                pc.Rect(1, 15, 26, 4, suit);
                pc.Rect(4, 19, 21, 3, suit);
                pc.Rect(11, 13, 5, 10, shirt);
                pc.Rect(12, 24, 3, 2, new Color(0.7f, 0.1f, 0.1f));   // 나비넥타이
                // 머리
                pc.Rect(10, 26, 7, 8, skin);
                pc.Rect(9, 30, 9, 4, skin);
                pc.Rect(10, 34, 7, 5, suit);                          // 머리카락
                pc.Set(12, 33, new Color(0f, 0.75f, 1f));
                pc.Set(16, 33, new Color(0f, 0.75f, 1f));
                pc.HLine(12, 14, 28, new Color(1f, 0.33f, 0.33f));    // 입
                dealerFallback = pc.ToSprite("DealerFallback");
                return dealerFallback;
            }
        }

        /// <summary>방어 시 딜러 뒤에 뜨는 청록 디더 후광 (40×44).</summary>
        public static Sprite Barrier
        {
            get
            {
                if (barrier != null) return barrier;
                var pc = new PixelCanvas(40, 44);
                for (int y = 0; y < 44; y++)
                for (int x = 0; x < 40; x++)
                {
                    float dx = (x + 0.5f - 20f) / 20f, dy = (y + 0.5f - 22f) / 22f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r > 1f) continue;
                    if (r > 0.9f) pc.Set(x, y, A(Teal, 0.9f));
                    else if (r * r * 0.7f > PixelCanvas.Bayer(x, y)) pc.Set(x, y, A(Teal, 0.45f));
                }
                barrier = pc.ToSprite("DealerBarrier");
                return barrier;
            }
        }

        /// <summary>카드 태울 때 손 위 불꽃 (7×10).</summary>
        public static Sprite Burn
        {
            get
            {
                if (burn != null) return burn;
                var pc = new PixelCanvas(7, 10);
                string[] rows = { "...Y...", "..YY...", "..YOY..", ".YOOY..", ".YORYY.", "YORROY.", "YORROOY", "YORRROY", ".YORRY.", "..YYY.." };
                var map = new System.Collections.Generic.Dictionary<char, Color>
                {
                    { 'Y', new Color(1f, 0.85f, 0.3f) }, { 'O', new Color(1f, 0.5f, 0.1f) }, { 'R', new Color(0.9f, 0.15f, 0.05f) },
                };
                for (int j = 0; j < rows.Length; j++)
                for (int i = 0; i < 7; i++)
                    if (map.TryGetValue(rows[j][i], out var c)) pc.Set(i, rows.Length - 1 - j, c);
                burn = pc.ToSprite("DealerBurn");
                return burn;
            }
        }

        /// <summary>1×1 흰 픽셀 (눈 등 단색 점, Image.color로 물들인다).</summary>
        public static Sprite Pixel
        {
            get
            {
                if (eye != null) return eye;
                var pc = new PixelCanvas(1, 1);
                pc.Set(0, 0, Color.white);
                eye = pc.ToSprite("TablePixel");
                return eye;
            }
        }
    }
}
