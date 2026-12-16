using System;
using System.Collections.Generic;
using SlotRogue.Core;
using UnityEngine;

namespace SlotRogue.View
{
    /// <summary>상점 구역 픽셀 아트: 유물 아이콘, 바닥·벽 텍스처, 간판, 종류 표식, 조준점.</summary>
    public static class ShopArt
    {
        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();

        static readonly Color Ink = new Color(0.04f, 0.02f, 0.03f);

        /// <summary>유물 아이콘 16×16 (외곽선 포함).</summary>
        public static Sprite RelicIcon(RelicType r) => Cached("relic_" + r, () =>
        {
            var c = new PixelCanvas(16, 16);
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
            return c.ToSprite("ShopRelic_" + r);
        });

        /// <summary>종류 표식 (9×9): 추가 + 초록, 강화 ▲ 금색, 제거 − 빨강.</summary>
        public static Sprite KindBadge(ShopItemKind kind) => Cached("badge_" + kind, () =>
        {
            var c = new PixelCanvas(9, 9);
            var body = KindColor(kind);
            c.Rect(1, 1, 7, 7, body);
            c.Frame(0, 0, 9, 9, Ink);
            var w = new Color(1f, 0.97f, 0.9f);
            switch (kind)
            {
                case ShopItemKind.AddSymbol: c.HLine(2, 6, 4, w); c.VLine(4, 2, 6, w); break;
                case ShopItemKind.UpgradeSymbol: c.HLine(2, 6, 3, w); c.HLine(3, 5, 4, w); c.Set(4, 5, w); break;
                case ShopItemKind.RemoveSymbol: c.HLine(2, 6, 4, w); break;
            }
            return c.ToSprite("ShopBadge_" + kind);
        });

        public static Color KindColor(ShopItemKind kind)
        {
            switch (kind)
            {
                case ShopItemKind.AddSymbol: return new Color(0.2f, 0.62f, 0.3f);
                case ShopItemKind.UpgradeSymbol: return new Color(0.85f, 0.62f, 0.15f);
                case ShopItemKind.RemoveSymbol: return new Color(0.72f, 0.14f, 0.14f);
                default: return Theme.Neon;
            }
        }

        /// <summary>네온 "SHOP" 간판 (40×13, 3×5 픽셀 글자).</summary>
        public static Sprite Sign => Cached("sign", () =>
        {
            var c = new PixelCanvas(40, 13);
            c.Rect(0, 0, 40, 13, new Color(0.08f, 0.03f, 0.05f));
            c.Frame(0, 0, 40, 13, new Color(0.95f, 0.25f, 0.55f));
            // 3×5 글자 (위→아래 행), 1픽셀 = 2×2
            string[] glyphs = { "111100111001111", "101101111101101", "111101101101111", "111101111100100" };
            for (int g = 0; g < 4; g++)
            for (int row = 0; row < 5; row++)
            for (int col = 0; col < 3; col++)
            {
                if (glyphs[g][row * 3 + col] != '1') continue;
                c.Rect(4 + g * 9 + col * 2, 10 - row * 2, 2, 2, Theme.Neon);
            }
            return c.ToSprite("ShopSign");
        });

        /// <summary>화면 중앙 조준점 (5×5).</summary>
        public static Sprite Crosshair => Cached("cross", () =>
        {
            var c = new PixelCanvas(5, 5);
            var w = new Color(1f, 0.95f, 0.85f, 0.9f);
            c.Set(2, 0, w); c.Set(2, 1, w); c.Set(2, 3, w); c.Set(2, 4, w);
            c.Set(0, 2, w); c.Set(1, 2, w); c.Set(3, 2, w); c.Set(4, 2, w);
            return c.ToSprite("ShopCross");
        });

        /// <summary>바닥 융단 (16×16 반복): 어두운 적색 마름모.</summary>
        public static Texture2D Carpet => CachedTex("carpet", () =>
        {
            var c = new PixelCanvas(16, 16);
            c.Clear(new Color(0.2f, 0.05f, 0.06f));
            var line = new Color(0.36f, 0.12f, 0.08f);
            for (int i = 0; i < 16; i++)
            {
                c.Set(i, (8 + i) % 16, line);
                c.Set(i, (24 - i) % 16, line);
            }
            c.Dither(0, 0, 16, 16, new Color(0.12f, 0.03f, 0.04f), 0.18f);
            c.Set(8, 8, Theme.Brass); c.Set(0, 0, Theme.Brass);
            return c.ToTexture("ShopCarpet");
        });

        /// <summary>벽 목재 패널 (16×16 반복).</summary>
        public static Texture2D WallPanel => CachedTex("wall", () =>
        {
            var c = new PixelCanvas(16, 16);
            c.Clear(new Color(0.16f, 0.08f, 0.05f));
            c.VLine(0, 0, 15, new Color(0.07f, 0.03f, 0.02f));
            c.VLine(8, 0, 15, new Color(0.1f, 0.05f, 0.03f));
            c.HLine(0, 15, 4, new Color(0.24f, 0.13f, 0.07f));
            c.Dither(0, 5, 16, 11, new Color(0.12f, 0.06f, 0.04f), 0.25f);
            return c.ToTexture("ShopWall");
        });

        /// <summary>받침대·카운터 (8×8): 짙은 돌 + 황동 띠.</summary>
        public static Texture2D Stone => CachedTex("stone", () =>
        {
            var c = new PixelCanvas(8, 8);
            c.Clear(new Color(0.2f, 0.18f, 0.2f));
            c.Dither(0, 0, 8, 8, new Color(0.13f, 0.12f, 0.14f), 0.35f);
            c.HLine(0, 7, 7, Theme.Brass);
            c.HLine(0, 7, 0, new Color(0.08f, 0.07f, 0.08f));
            return c.ToTexture("ShopStone");
        });

        /// <summary>자리 복귀 표식 (16×16, 바닥에 눕힌다): 금색 고리 + 화살표.</summary>
        public static Sprite SeatMarker => Cached("seat", () =>
        {
            var c = new PixelCanvas(16, 16);
            c.Disc(8f, 8f, 7.5f, Theme.Gold);
            c.Disc(8f, 8f, 6f, Color.clear);
            c.VLine(8, 3, 12, Theme.Gold);
            c.HLine(6, 10, 11, Theme.Gold);
            c.HLine(7, 9, 12, Theme.Gold);
            return c.ToSprite("ShopSeat");
        });

        static Sprite Cached(string key, Func<Sprite> make)
        {
            if (!sprites.TryGetValue(key, out var s) || s == null) sprites[key] = s = make();
            return s;
        }

        static Texture2D CachedTex(string key, Func<Texture2D> make)
        {
            if (!textures.TryGetValue(key, out var t) || t == null) textures[key] = t = make();
            return t;
        }
    }
}
