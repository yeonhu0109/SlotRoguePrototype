using System;
using System.IO;
using SlotRogue.Core;
using SlotRogue.Game;
using UnityEditor;
using UnityEngine;

namespace SlotRogue.EditorTools
{
    /// <summary>
    /// 상점 픽셀 아트 PNG 굽기 (에디터 전용, 한 번 실행해 에셋으로 저장 — 이후 PNG가 원본).
    /// 프로토타입 ShopArt의 그림을 그대로 옮겼다.
    ///   Art/Icons/Relics/&lt;RelicType&gt;.png  — 유물 아이콘 16×16 (외곽선 포함, VisualCatalog.RelicIcon)
    ///   Art/Shop/Sign.png, Badge_*.png, Crosshair.png, SeatMarker.png, Panel.png(9-slice), Stone.png·Carpet.png(반복 텍스처)
    /// </summary>
    public static class ShopArtBaker
    {
        public const string RelicFolder = ProjectSetup.Root + "/Art/Icons/Relics";
        public const string ArtFolder = ProjectSetup.Root + "/Art/Shop";

        public static string RelicPath(RelicType r) => $"{RelicFolder}/{r}.png";
        public static string BadgePath(ShopItemKind k) => $"{ArtFolder}/Badge_{k}.png";
        public const string SignPath = ArtFolder + "/Sign.png";
        public const string CrosshairPath = ArtFolder + "/Crosshair.png";
        public const string SeatMarkerPath = ArtFolder + "/SeatMarker.png";
        public const string PanelPath = ArtFolder + "/Panel.png";
        public const string StonePath = ArtFolder + "/Stone.png";
        public const string CarpetPath = ArtFolder + "/Carpet.png";

        static readonly Color Ink = new Color(0.04f, 0.02f, 0.03f);

        [MenuItem("SlotRogue/Bake/Shop Art (Relic Icons, Sign, UI)")]
        public static void BakeAll()
        {
            Directory.CreateDirectory(RelicFolder);
            Directory.CreateDirectory(ArtFolder);
            foreach (RelicType r in Enum.GetValues(typeof(RelicType)))
                File.WriteAllBytes(RelicPath(r), RelicIcon(r).EncodePng());
            foreach (var k in new[] { ShopItemKind.AddSymbol, ShopItemKind.UpgradeSymbol, ShopItemKind.RemoveSymbol })
                File.WriteAllBytes(BadgePath(k), KindBadge(k).EncodePng());
            File.WriteAllBytes(SignPath, Sign().EncodePng());
            File.WriteAllBytes(CrosshairPath, Crosshair().EncodePng());
            File.WriteAllBytes(SeatMarkerPath, SeatMarker().EncodePng());
            File.WriteAllBytes(PanelPath, Panel(Theme.Panel, Theme.PanelBorder).EncodePng());
            File.WriteAllBytes(StonePath, Stone().EncodePng());
            File.WriteAllBytes(CarpetPath, Carpet().EncodePng());
            AssetDatabase.Refresh();

            // 9-slice 테두리 (텍셀: 왼·아래·오른·위)
            var panel = (TextureImporter)AssetImporter.GetAtPath(PanelPath);
            if (panel.spriteBorder != new Vector4(3, 3, 3, 3))
            {
                panel.spriteBorder = new Vector4(3, 3, 3, 3);
                panel.SaveAndReimport();
            }
            // 3D 표면 반복 텍스처
            foreach (var path in new[] { StonePath, CarpetPath })
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                if (ti.wrapMode == TextureWrapMode.Repeat) continue;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.SaveAndReimport();
            }
        }

        /// <summary>유물 아이콘 16×16 (외곽선 포함).</summary>
        static ShopPixelCanvas RelicIcon(RelicType r)
        {
            var c = new ShopPixelCanvas(16, 16);
            switch (r)
            {
                case RelicType.LuckyCoin:
                    c.Disc(8f, 8f, 6.5f, new Color(0.75f, 0.52f, 0.1f));
                    c.Disc(8f, 8f, 5f, Theme.Gold);
                    c.Disc(7f, 9f, 2.5f, new Color(1f, 0.93f, 0.6f));
                    c.VLine(8, 5, 11, new Color(0.75f, 0.52f, 0.1f));
                    break;
                case RelicType.AmmoBelt:
                    c.Rect(1, 6, 14, 5, new Color(0.38f, 0.2f, 0.1f));
                    c.HLine(1, 14, 10, new Color(0.55f, 0.32f, 0.16f));
                    for (int x = 2; x < 14; x += 3)
                    {
                        c.Rect(x, 8, 2, 6, Theme.Brass);
                        c.Rect(x, 12, 2, 2, new Color(0.7f, 0.45f, 0.3f));
                    }
                    break;
                case RelicType.SteelVest:
                    c.Rect(3, 2, 10, 11, Theme.Steel);
                    c.Rect(5, 11, 6, 3, Color.clear);
                    c.Rect(1, 10, 3, 4, Theme.Steel);
                    c.Rect(12, 10, 3, 4, Theme.Steel);
                    c.VLine(8, 2, 10, new Color(0.3f, 0.38f, 0.5f));
                    c.HLine(4, 12, 6, new Color(0.8f, 0.86f, 0.95f));
                    break;
                case RelicType.RegularCustomer:
                    c.Rect(2, 3, 12, 10, new Color(0.9f, 0.85f, 0.72f));
                    c.Frame(2, 3, 12, 10, Theme.Blood);
                    c.Rect(5, 6, 6, 4, Theme.Blood);
                    c.Set(4, 3, Color.clear); c.Set(11, 12, Color.clear);
                    break;
                case RelicType.JackpotLamp:
                    c.Disc(8f, 10f, 5f, new Color(1f, 0.85f, 0.35f));
                    c.Disc(7f, 11f, 2f, new Color(1f, 1f, 0.85f));
                    c.Rect(6, 2, 4, 4, Theme.Brass);
                    c.HLine(6, 9, 3, new Color(0.5f, 0.38f, 0.15f));
                    break;
                default: // BloodRing
                    c.Disc(8f, 6.5f, 5f, Theme.Brass);
                    c.Disc(8f, 6.5f, 3f, Color.clear);
                    c.Disc(8f, 12f, 2.6f, Theme.Blood);
                    c.Set(7, 13, new Color(1f, 0.55f, 0.55f));
                    break;
            }
            c.Outline(Ink);
            return c;
        }

        /// <summary>종류 표식 (9×9): 추가 + 초록, 강화 ▲ 금색, 제거 − 빨강.</summary>
        static ShopPixelCanvas KindBadge(ShopItemKind kind)
        {
            var c = new ShopPixelCanvas(9, 9);
            c.Rect(1, 1, 7, 7, ShopArea.KindColor(kind));
            c.Frame(0, 0, 9, 9, Ink);
            var w = new Color(1f, 0.97f, 0.9f);
            switch (kind)
            {
                case ShopItemKind.AddSymbol: c.HLine(2, 6, 4, w); c.VLine(4, 2, 6, w); break;
                case ShopItemKind.UpgradeSymbol: c.HLine(2, 6, 3, w); c.HLine(3, 5, 4, w); c.Set(4, 5, w); break;
                case ShopItemKind.RemoveSymbol: c.HLine(2, 6, 4, w); break;
            }
            return c;
        }

        /// <summary>네온 "SHOP" 간판 (40×13, 3×5 픽셀 글자를 2배로).</summary>
        static ShopPixelCanvas Sign()
        {
            var c = new ShopPixelCanvas(40, 13);
            c.Rect(0, 0, 40, 13, new Color(0.08f, 0.03f, 0.05f));
            c.Frame(0, 0, 40, 13, new Color(0.95f, 0.25f, 0.55f));
            string[] glyphs = { "111100111001111", "101101111101101", "111101101101111", "111101111100100" };
            for (int g = 0; g < 4; g++)
            for (int row = 0; row < 5; row++)
            for (int col = 0; col < 3; col++)
            {
                if (glyphs[g][row * 3 + col] != '1') continue;
                c.Rect(4 + g * 9 + col * 2, 10 - row * 2, 2, 2, Theme.Neon);
            }
            return c;
        }

        /// <summary>화면 중앙 조준점 (5×5).</summary>
        static ShopPixelCanvas Crosshair()
        {
            var c = new ShopPixelCanvas(5, 5);
            var w = new Color(1f, 0.95f, 0.85f, 0.9f);
            c.Set(2, 0, w); c.Set(2, 1, w); c.Set(2, 3, w); c.Set(2, 4, w);
            c.Set(0, 2, w); c.Set(1, 2, w); c.Set(3, 2, w); c.Set(4, 2, w);
            return c;
        }

        /// <summary>자리 복귀 표식 (16×16, 바닥에 눕힌다): 금색 고리 + 화살표.</summary>
        static ShopPixelCanvas SeatMarker()
        {
            var c = new ShopPixelCanvas(16, 16);
            c.Disc(8f, 8f, 7.5f, Theme.Gold);
            c.Disc(8f, 8f, 6f, Color.clear);
            c.VLine(8, 3, 12, Theme.Gold);
            c.HLine(6, 10, 11, Theme.Gold);
            c.HLine(7, 9, 12, Theme.Gold);
            return c;
        }

        /// <summary>패널 9-slice (7×7, 테두리 3텍셀): 그림자 + 테두리 + 안쪽 음영 (프로토타입 HudArt.Panel).</summary>
        static ShopPixelCanvas Panel(Color body, Color border)
        {
            var c = new ShopPixelCanvas(7, 7);
            var dark = new Color(0f, 0f, 0f, Mathf.Max(body.a, border.a));
            c.Rect(1, 0, 5, 7, dark);
            c.Rect(0, 1, 7, 5, dark);
            c.Rect(1, 1, 5, 5, border);
            var shade = Color.Lerp(body, Color.black, 0.45f);
            shade.a = body.a;
            c.Rect(2, 2, 3, 3, shade);
            c.Rect(2, 2, 3, 2, body);
            return c;
        }

        /// <summary>상점 바닥 융단 (16×16 반복): 어두운 적색 마름모.</summary>
        static ShopPixelCanvas Carpet()
        {
            var c = new ShopPixelCanvas(16, 16);
            c.Clear(new Color(0.2f, 0.05f, 0.06f));
            var line = new Color(0.36f, 0.12f, 0.08f);
            for (int i = 0; i < 16; i++)
            {
                c.Set(i, (8 + i) % 16, line);
                c.Set(i, (24 - i) % 16, line);
            }
            c.Dither(0, 0, 16, 16, new Color(0.12f, 0.03f, 0.04f), 0.18f);
            c.Set(8, 8, Theme.Brass); c.Set(0, 0, Theme.Brass);
            return c;
        }

        /// <summary>받침대·카운터 (8×8 반복): 짙은 돌 + 황동 띠.</summary>
        static ShopPixelCanvas Stone()
        {
            var c = new ShopPixelCanvas(8, 8);
            c.Clear(new Color(0.2f, 0.18f, 0.2f));
            c.Dither(0, 0, 8, 8, new Color(0.13f, 0.12f, 0.14f), 0.35f);
            c.HLine(0, 7, 7, Theme.Brass);
            c.HLine(0, 7, 0, new Color(0.08f, 0.07f, 0.08f));
            return c;
        }
    }
}
