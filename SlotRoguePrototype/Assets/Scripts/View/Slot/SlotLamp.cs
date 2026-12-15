using UnityEngine;

namespace SlotRogue.View
{
    /// <summary>작은 전구 (Unlit 구 + 카메라를 향한 SoftGlow 헤일로). 밝기 0..1과 색으로 제어.</summary>
    sealed class SlotLamp
    {
        readonly Renderer bulb, halo;
        readonly Color offColor;
        readonly float haloAlpha;
        float level = -1f;
        Color color;

        public SlotLamp(Transform parent, string name, Vector3 localPos, float size, Color offColor, Vector3 cameraPos,
            float haloScale = 5f, float haloAlpha = 0.8f)
        {
            this.offColor = offColor;
            this.haloAlpha = haloAlpha;
            bulb = SlotArt.Prim(PrimitiveType.Sphere, parent, name, localPos, Vector3.one * size, SlotArt.Unlit).GetComponent<Renderer>();
            bulb.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            halo = SlotArt.Billboard(parent, name + "_Halo", localPos, size * haloScale, SlotArt.LampGlow, cameraPos, size * 1.5f);
            Set(0f, Color.white);
        }

        public float Level => level;

        public void Set(float value, Color c)
        {
            value = Mathf.Clamp01(value);
            if (Mathf.Approximately(value, level) && c == color) return;
            level = value;
            color = c;
            SlotArt.Tint(bulb, Color.Lerp(offColor, Color.Lerp(c, Color.white, 0.4f), value));
            halo.enabled = value > 0.01f;
            if (halo.enabled) SlotArt.Tint(halo, new Color(c.r, c.g, c.b, value * haloAlpha));
        }
    }
}
