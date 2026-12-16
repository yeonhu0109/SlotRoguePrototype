using System.Collections.Generic;
using SlotRogue.Core;
using UnityEngine;

namespace SlotRogue.View
{
    /// <summary>어둡고 서늘한 지하 카지노 팔레트 + 공용 폰트.</summary>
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

        static Font font;
        /// <summary>
        /// 한글 픽셀 폰트 Galmuri11 (Resources/Fonts, SIL OFL 1.1). 없으면 한글이 나오는 OS 폰트.
        /// 픽셀 폰트라 크기는 11의 배수(22, 33, 44…)에 가까울수록 또렷하다.
        /// </summary>
        public static Font Font
        {
            get
            {
                if (font != null) return font;
                font = Resources.Load<Font>("Fonts/Galmuri11");
                if (font == null)
                    font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Arial" }, 32);
                return font;
            }
        }
    }

    /// <summary>
    /// 빌드에서 셰이더가 빠지지 않도록 안전한 머티리얼만 만든다.
    /// - Lit: Resources/Materials/LitBase.mat(Standard) 복제 → 색/금속/광택만 바꿀 것.
    ///   키워드(_EMISSION 등)는 빌드에서 변형이 빠질 수 있어 쓰지 않는다.
    /// - Unlit: Sprites/Default (항상 포함되는 셰이더). 텍스처·투명·발광 느낌은 이걸로.
    /// </summary>
    public static class Materials
    {
        static Material litTemplate;

        public static Material Lit(Color color, float metallic = 0f, float smoothness = 0.3f)
        {
            if (litTemplate == null)
            {
                litTemplate = Resources.Load<Material>("Materials/LitBase");
                if (litTemplate == null)
                {
                    Debug.LogError("Resources/Materials/LitBase.mat 없음 — 메뉴 SlotRogue/Ensure Runtime Assets 실행 필요");
                    litTemplate = new Material(Shader.Find("Standard"));
                }
            }
            var m = new Material(litTemplate) { color = color };
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Glossiness", smoothness);
            return m;
        }

        /// <summary>
        /// 픽셀 텍스처를 입힌 조명 머티리얼 (저해상도 3D 표면: 벽·바닥·테이블·캐비닛).
        /// 텍스처는 Point 필터로 바꾼다. tiling으로 반복 횟수를 정한다.
        /// </summary>
        public static Material PixelLit(Texture texture, Color tint, Vector2 tiling = default, float smoothness = 0.1f, float metallic = 0f)
        {
            var m = Lit(tint, metallic, smoothness);
            if (texture != null)
            {
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Repeat;
                m.mainTexture = texture;
                m.mainTextureScale = tiling == default ? Vector2.one : tiling;
            }
            return m;
        }

        public static Material Unlit(Color color, Texture texture = null)
        {
            var m = new Material(Shader.Find("Sprites/Default")) { color = color };
            if (texture != null) m.mainTexture = texture;
            return m;
        }
    }
}
