using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.View
{
    /// <summary>작은 픽셀 전구 (3×3 전구 + 9×9 헤일로). 밝기 0..1과 색으로 제어.</summary>
    sealed class SlotLamp
    {
        readonly Image bulb, halo;
        readonly Color offColor;
        readonly float haloAlpha;
        float level = -1f;
        Color color;

        /// <param name="x">전구 왼쪽 아래 (아트 픽셀, 부모 기준)</param>
        public SlotLamp(Transform parent, string name, int x, int y, Color offColor, float haloAlpha = 0.7f)
        {
            this.offColor = offColor;
            this.haloAlpha = haloAlpha;
            halo = SlotArt.Px(parent, name + "_Halo", SlotArt.Halo, x - 3, y - 3);
            bulb = SlotArt.Px(parent, name, SlotArt.Bulb, x, y);
            Set(0f, Color.white);
        }

        public float Level => level;

        public void Set(float value, Color c)
        {
            value = Mathf.Clamp01(value);
            if (Mathf.Approximately(value, level) && c == color) return;
            level = value;
            color = c;
            bulb.color = Color.Lerp(offColor, Color.Lerp(c, Color.white, 0.35f), value);
            halo.enabled = value > 0.01f;
            if (halo.enabled) halo.color = new Color(c.r, c.g, c.b, value * haloAlpha);
        }
    }
}
