using UnityEngine;

namespace SlotRogue.Game
{
    /// <summary>렌더러 색 바꾸기 (머티리얼 공유 유지). Sprites/Default는 _Color, URP Lit은 _BaseColor를 쓴다.</summary>
    public static class SlotTint
    {
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static MaterialPropertyBlock block;

        public static void Set(Renderer r, Color c)
        {
            if (r == null) return;
            block ??= new MaterialPropertyBlock();
            block.Clear();
            block.SetColor(ColorId, c);
            block.SetColor(BaseColorId, c);
            r.SetPropertyBlock(block);
        }

        public static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        /// <summary>번쩍임 알파를 8단계로 끊는다 (픽셀 화면에서 부드러운 페이드 대신 계단).</summary>
        public static float Quantize(float a) => Mathf.Round(Mathf.Clamp01(a) * 8f) / 8f;
    }

    /// <summary>작은 전구 (Unlit 구 + 카메라를 향한 SoftGlow 헤일로). 밝기 0..1과 색으로 제어.</summary>
    public sealed class SlotLamp : MonoBehaviour
    {
        [SerializeField] Renderer bulb;
        [SerializeField] Renderer halo;
        [Tooltip("꺼졌을 때 전구 색")]
        [SerializeField] Color offColor = new Color(0.22f, 0.08f, 0.06f);
        [Tooltip("켜졌을 때 헤일로 최대 알파")]
        [SerializeField, Range(0f, 1f)] float haloAlpha = 0.8f;

        float level = -1f;
        Color color;

        public float Level => level;

        void Awake()
        {
            if (level < 0f) Set(0f, Color.white);
        }

        public void Set(float value, Color c)
        {
            value = Mathf.Clamp01(value);
            if (Mathf.Approximately(value, level) && c == color) return;
            level = value;
            color = c;
            SlotTint.Set(bulb, Color.Lerp(offColor, Color.Lerp(c, Color.white, 0.4f), value));
            if (halo == null) return;
            halo.enabled = value > 0.01f;
            if (halo.enabled) SlotTint.Set(halo, new Color(c.r, c.g, c.b, value * haloAlpha));
        }
    }
}
