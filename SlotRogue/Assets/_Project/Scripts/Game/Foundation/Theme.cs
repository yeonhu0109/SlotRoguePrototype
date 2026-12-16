using System.Collections.Generic;
using SlotRogue.Core;
using UnityEngine;

namespace SlotRogue.Game
{
    /// <summary>어둡고 서늘한 지하 카지노 팔레트. 폰트는 TMP 기본 폰트(Galmuri11)로 TMP Settings에서 지정.</summary>
    public static class Theme
    {
        public static readonly Color Background = new Color(0.02f, 0.018f, 0.022f);
        public static readonly Color Felt = new Color(0.05f, 0.2f, 0.16f);
        public static readonly Color FeltDark = new Color(0.025f, 0.09f, 0.075f);
        public static readonly Color Wood = new Color(0.22f, 0.1f, 0.05f);
        public static readonly Color Brass = new Color(0.85f, 0.65f, 0.28f);
        public static readonly Color Gold = new Color(1f, 0.8f, 0.32f);
        public static readonly Color Blood = new Color(0.82f, 0.1f, 0.12f);
        public static readonly Color Steel = new Color(0.55f, 0.66f, 0.8f);
        public static readonly Color Neon = new Color(0.35f, 0.95f, 0.9f);

        public static readonly Color Text = new Color(0.94f, 0.91f, 0.86f);
        public static readonly Color TextDim = new Color(0.62f, 0.58f, 0.55f);
        public static readonly Color Panel = new Color(0.05f, 0.04f, 0.05f, 0.88f);
        public static readonly Color PanelBorder = new Color(0.45f, 0.35f, 0.2f);
        public static readonly Color Disabled = new Color(0.35f, 0.33f, 0.33f);

        static readonly Dictionary<SymbolType, Color> SymbolColors = new Dictionary<SymbolType, Color>
        {
            { SymbolType.Revolver, new Color(0.9f, 0.62f, 0.32f) },
            { SymbolType.SteelChip, new Color(0.55f, 0.7f, 0.95f) },
            { SymbolType.BloodKnife, new Color(0.92f, 0.22f, 0.25f) },
            { SymbolType.Joker, new Color(0.72f, 0.42f, 0.95f) },
            { SymbolType.RussianRoulette, new Color(0.75f, 0.75f, 0.8f) },
            { SymbolType.GoldenChip, new Color(1f, 0.82f, 0.3f) },
            { SymbolType.DoubleDown, new Color(0.4f, 0.92f, 0.55f) },
            { SymbolType.DealerEye, new Color(0.38f, 0.88f, 0.95f) },
        };

        public static Color SymbolColor(SymbolType s) => SymbolColors[s];
    }
}
