using System;
using SlotRogue.Game;
using UnityEditor;
using UnityEngine;

namespace SlotRogue.EditorTools
{
    /// <summary>
    /// HUD 픽셀 아트 PNG 굽기 (프로토타입 HudArt 그림 그대로). 결과: Art/Hud/*.png — 한 번 구우면 PNG가 원본.
    /// 아이콘 10×10(외곽선 포함) = 60단위, 패널은 9-slice(테두리 3텍셀 = 18단위).
    /// </summary>
    public static class HudArtBaker
    {
        public const string Folder = "Assets/_Project/Art/Hud";

        public static string PathOf(string name) => $"{Folder}/{name}.png";

        public static Sprite Load(string name)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(PathOf(name));
            if (s == null) throw new InvalidOperationException($"HUD 스프라이트 없음: {PathOf(name)} (먼저 Bake)");
            return s;
        }

        const int IconPx = 10;

        // 패널 색 (프로토타입 HudView/HudOverlay 값)
        public static readonly Color HudBody = new Color(0.06f, 0.045f, 0.05f, 0.94f);
        public static readonly Color HudBorder = new Color(0.5f, 0.38f, 0.2f, 1f);
        static readonly Color PlateBody = new Color(0.05f, 0.04f, 0.05f, 0.95f);

        [MenuItem("SlotRogue/Bake/Hud Art")]
        public static void BakeAll()
        {
            // 아이콘
            HudPixelCanvas.Pixelate(IconPx, DrawSword).Save(PathOf("Sword"));
            HudPixelCanvas.Pixelate(IconPx, DrawShield).Save(PathOf("Shield"));
            HudPixelCanvas.Pixelate(IconPx, DrawStakeUp).Save(PathOf("StakeUp"));
            HudPixelCanvas.Pixelate(IconPx, DrawFlame).Save(PathOf("Flame"));
            HudPixelCanvas.Pixelate(IconPx, DrawHeart).Save(PathOf("Heart"));
            HudPixelCanvas.Pixelate(IconPx, DrawToken).Save(PathOf("Token"));
            HudPixelCanvas.Pixelate(IconPx, DrawChip).Save(PathOf("Chip"));
            HudPixelCanvas.Pixelate(IconPx, DrawBan).Save(PathOf("Ban"));

            // 직접 찍은 픽셀
            Orb().Save(PathOf("Orb"));
            Diamond().Save(PathOf("Diamond"));
            BarSegment().Save(PathOf("BarSegment"));
            Vignette().Save(PathOf("Vignette"));
            HudPixelCanvas.SoftGlow().Save(PathOf("SoftGlow"));

            // 패널 (9-slice)
            var b = HudPixelCanvas.PanelBorder;
            HudPixelCanvas.Panel(HudBody, HudBorder).Save(PathOf("PanelHud"), b);
            HudPixelCanvas.Panel(new Color(0.03f, 0.025f, 0.03f, 0.72f), Color.clear).Save(PathOf("PanelLog"), b);
            HudPixelCanvas.Panel(new Color(0.08f, 0.02f, 0.03f, 1f), new Color(0.3f, 0.22f, 0.12f, 1f)).Save(PathOf("PanelBar"), b);
            var gold = Theme.Gold;
            HudPixelCanvas.Panel(new Color(0.05f, 0.035f, 0.04f, 0.95f), new Color(gold.r * 0.7f, gold.g * 0.7f, gold.b * 0.7f, 1f)).Save(PathOf("PanelBanner"), b);
            HudPixelCanvas.Panel(PlateBody, new Color(0.85f, 0.12f, 0.12f, 1f)).Save(PathOf("PlateSword"), b);
            HudPixelCanvas.Panel(PlateBody, new Color(0.35f, 0.55f, 0.9f, 1f)).Save(PathOf("PlateShield"), b);
            HudPixelCanvas.Panel(PlateBody, new Color(0.85f, 0.62f, 0.2f, 1f)).Save(PathOf("PlateStake"), b);
            HudPixelCanvas.Panel(PlateBody, new Color(0.95f, 0.42f, 0.1f, 1f)).Save(PathOf("PlateFlame"), b);
            var buttonBody = new Color(0.16f, 0.12f, 0.1f, 1f);
            HudPixelCanvas.Panel(buttonBody, Theme.Gold).Save(PathOf("ButtonVictory"), b);
            HudPixelCanvas.Panel(buttonBody, Theme.Blood).Save(PathOf("ButtonDefeat"), b);

            // 알약 (9-slice 1텍셀)
            // 상태 칩: 흰 테두리 + 회색(0.2) 속 → Image.color로 틴트하면 테두리 = 색, 속 = 색 × 0.2 (프로토타입과 같음)
            HudPixelCanvas.Pill(new Color(0.2f, 0.2f, 0.2f, 1f), Color.white).Save(PathOf("PillStatus"), HudPixelCanvas.PillBorder);
            // 잭팟 게이지 칸: 흰 속 + 검은 테두리 (틴트)
            HudPixelCanvas.Pill(Color.white, new Color(0.05f, 0.04f, 0.03f, 1f)).Save(PathOf("PillGauge"), HudPixelCanvas.PillBorder);

            AssetDatabase.Refresh();
        }

        // ───────────── 아이콘 그림 (Painter, -1~1 좌표) ─────────────

        static void DrawSword(Painter p)
        {
            Func<Vector2, float> blade = q => Mathf.Min(
                Sdf.Segment(q, new Vector2(-0.3f, -0.3f), new Vector2(0.5f, 0.5f), 0.14f),
                Sdf.Triangle(q, new Vector2(0.38f, 0.62f), new Vector2(0.62f, 0.38f), new Vector2(0.82f, 0.82f)));
            Func<Vector2, float> guard = q => Sdf.Segment(q, new Vector2(-0.6f, -0.1f), new Vector2(-0.1f, -0.6f), 0.11f);
            Func<Vector2, float> handle = q => Mathf.Min(
                Sdf.Segment(q, new Vector2(-0.38f, -0.38f), new Vector2(-0.66f, -0.66f), 0.1f),
                Sdf.Circle(q, new Vector2(-0.74f, -0.74f), 0.13f));
            p.Fill(blade, new Color(0.9f, 0.9f, 0.94f));
            p.Fill(q => Mathf.Max(blade(q), (q.x - q.y) * 0.7f), new Color(0.6f, 0.6f, 0.7f));
            p.Fill(guard, new Color(0.85f, 0.65f, 0.28f));
            p.Fill(handle, new Color(0.5f, 0.12f, 0.12f));
        }

        static void DrawShield(Painter p)
        {
            Func<Vector2, float> shape = q => Mathf.Min(
                Sdf.Box(q, new Vector2(0f, 0.28f), new Vector2(0.72f, 0.56f), 0.1f),
                Sdf.Triangle(q, new Vector2(-0.72f, 0.1f), new Vector2(0.72f, 0.1f), new Vector2(0f, -0.92f)));
            p.Fill(shape, new Color(0.62f, 0.75f, 0.92f));
            p.Fill(q => shape(q) + 0.18f, new Color(0.3f, 0.45f, 0.68f));
            p.Fill(q => Mathf.Max(shape(q) + 0.18f, q.x), new Color(0.4f, 0.56f, 0.8f));
        }

        static void DrawStakeUp(Painter p)
        {
            for (int i = 0; i < 3; i++)
            {
                float y = -0.62f + i * 0.3f;
                Func<Vector2, float> chip = q => Sdf.Box(q, new Vector2(-0.22f, y), new Vector2(0.55f, 0.14f), 0.05f);
                p.Fill(chip, i % 2 == 0 ? new Color(0.8f, 0.14f, 0.16f) : new Color(0.92f, 0.88f, 0.8f));
            }
            Func<Vector2, float> arrow = q => Mathf.Min(
                Sdf.Triangle(q, new Vector2(0.22f, 0.3f), new Vector2(0.94f, 0.3f), new Vector2(0.58f, 0.92f)),
                Sdf.Box(q, new Vector2(0.58f, -0.05f), new Vector2(0.16f, 0.38f), 0f));
            p.Fill(arrow, new Color(1f, 0.8f, 0.32f));
        }

        static void DrawFlame(Painter p)
        {
            Func<Vector2, float> outer = q => Mathf.Min(
                Sdf.Circle(q, new Vector2(0f, -0.32f), 0.58f),
                Sdf.Triangle(q, new Vector2(-0.5f, -0.2f), new Vector2(0.5f, -0.2f), new Vector2(0.08f, 0.95f)));
            Func<Vector2, float> mid = q => Mathf.Min(
                Sdf.Circle(q, new Vector2(0f, -0.42f), 0.38f),
                Sdf.Triangle(q, new Vector2(-0.32f, -0.36f), new Vector2(0.32f, -0.36f), new Vector2(-0.04f, 0.5f)));
            p.Fill(outer, new Color(0.92f, 0.28f, 0.08f));
            p.Fill(mid, new Color(1f, 0.62f, 0.15f));
            p.Fill(q => Sdf.Circle(q, new Vector2(0f, -0.5f), 0.2f), new Color(1f, 0.92f, 0.55f));
        }

        static void DrawHeart(Painter p)
        {
            Func<Vector2, float> shape = q => Mathf.Min(
                Mathf.Min(Sdf.Circle(q, new Vector2(-0.4f, 0.28f), 0.46f), Sdf.Circle(q, new Vector2(0.4f, 0.28f), 0.46f)),
                Sdf.Triangle(q, new Vector2(-0.84f, 0.18f), new Vector2(0.84f, 0.18f), new Vector2(0f, -0.86f)));
            p.Fill(shape, new Color(0.85f, 0.12f, 0.15f));
            p.Fill(q => Sdf.Circle(q, new Vector2(-0.42f, 0.38f), 0.16f), new Color(1f, 0.7f, 0.7f));
        }

        static void DrawToken(Painter p)
        {
            p.Fill(q => Sdf.Circle(q, Vector2.zero, 0.95f), new Color(0.3f, 0.62f, 0.66f));
            p.Fill(q => Sdf.Circle(q, Vector2.zero, 0.72f), new Color(0.18f, 0.4f, 0.46f));
            Func<Vector2, float> ring = q => Mathf.Max(Mathf.Abs(Sdf.Circle(q, Vector2.zero, 0.42f)) - 0.13f,
                -Sdf.Box(q, new Vector2(0.4f, 0.4f), new Vector2(0.24f, 0.24f), 0f));
            p.Fill(ring, new Color(0.9f, 0.97f, 0.95f));
        }

        static void DrawChip(Painter p)
        {
            p.Fill(q => Sdf.Circle(q, Vector2.zero, 0.95f), new Color(0.95f, 0.72f, 0.2f));
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI * 0.5f;
                var c = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.78f;
                p.Fill(q => Sdf.Circle(q, c, 0.18f), new Color(0.6f, 0.1f, 0.1f));
            }
            p.Fill(q => Sdf.Circle(q, Vector2.zero, 0.5f), new Color(0.75f, 0.5f, 0.1f));
            p.Fill(q => Sdf.Circle(q, Vector2.zero, 0.3f), new Color(1f, 0.88f, 0.45f));
        }

        static void DrawBan(Painter p)
        {
            Func<Vector2, float> ring = q => Mathf.Abs(Sdf.Circle(q, Vector2.zero, 0.7f)) - 0.17f;
            Func<Vector2, float> bar = q => Sdf.Segment(q, new Vector2(-0.5f, 0.5f), new Vector2(0.5f, -0.5f), 0.16f);
            p.Fill(q => Mathf.Min(ring(q), bar(q)), new Color(0.38f, 0.88f, 0.95f));
        }

        // ───────────── 직접 찍은 픽셀 ─────────────

        /// <summary>AP 구슬 9×9 (회색조 — Image.color로 틴트).</summary>
        static HudPixelCanvas Orb()
        {
            var c = new HudPixelCanvas(9, 9);
            c.Disc(4.5f, 4.5f, 4.5f, new Color(0.1f, 0.1f, 0.1f));
            c.Disc(4.5f, 4.5f, 3.6f, new Color(0.62f, 0.62f, 0.62f));
            c.Disc(4f, 5f, 2.4f, new Color(0.82f, 0.82f, 0.82f));
            c.Set(3, 6, Color.white);
            c.Set(3, 5, Color.white);
            c.Set(2, 5, Color.white);
            return c;
        }

        /// <summary>층 진행 마름모 5×7 (흰색, 틴트).</summary>
        static HudPixelCanvas Diamond()
        {
            var c = new HudPixelCanvas(5, 7);
            for (int y = 0; y < 7; y++)
            {
                int half = 3 - Mathf.Abs(y - 3);
                int hw = Mathf.Min(2, half);
                c.HLine(2 - hw, 2 + hw, y, Color.white);
            }
            return c;
        }

        /// <summary>바 채움 칸 (8×4, 흰색 틴트, Tiled로 반복): 위 하이라이트 + 오른쪽 1픽셀 칸막이.</summary>
        static HudPixelCanvas BarSegment()
        {
            var c = new HudPixelCanvas(8, 4);
            c.Rect(0, 0, 7, 4, new Color(0.78f, 0.78f, 0.78f));
            c.HLine(0, 6, 3, Color.white);
            c.HLine(0, 6, 0, new Color(0.55f, 0.55f, 0.55f));
            c.VLine(7, 0, 3, new Color(0f, 0f, 0f, 0.55f));
            return c;
        }

        /// <summary>가장자리가 불투명한 비네트 (흰색 — 틴트). 80×45 텍셀, 알파 4단계 + 디더.</summary>
        static HudPixelCanvas Vignette()
        {
            const int w = 80, h = 45;
            var c = new HudPixelCanvas(w, h);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f) / w * 2f - 1f, dy = (y + 0.5f) / h * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.2f;
                float a = Mathf.Clamp01((d - 0.42f) / 0.6f);
                float level = Mathf.Floor(a * 4f + HudPixelCanvas.Bayer(x, y)) / 4f;
                if (level > 0f) c.Set(x, y, new Color(1f, 1f, 1f, Mathf.Min(1f, level)));
            }
            return c;
        }
    }
}
