using UnityEngine;

namespace SlotRogue.Game
{
    /// <summary>스케일 펀치 (값 변화/등장 강조).</summary>
    public sealed class HudPop : MonoBehaviour
    {
        float t = 1f, amount;
        const float Duration = 0.32f;

        public void Pop(float strength = 0.25f)
        {
            amount = strength;
            t = 0f;
        }

        void Update()
        {
            if (t >= 1f) return;
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / Duration);
            float k = Mathf.Sin(t * Mathf.PI) * (1f - t * 0.4f);
            transform.localScale = Vector3.one * (1f + amount * k);
            if (t >= 1f) transform.localScale = Vector3.one;
        }
    }
}
