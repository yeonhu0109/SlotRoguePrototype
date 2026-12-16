using UnityEngine;

namespace SlotRogue.Game
{
    /// <summary>아이콘 + 숫자 배지 (방어/판돈 등). 0이면 흐리게.</summary>
    public sealed class HudBadge : MonoBehaviour
    {
        [SerializeField] HudLabel text;
        [SerializeField] HudPop pop;
        [SerializeField] CanvasGroup group;

        int value = int.MinValue;

        public RectTransform Root => (RectTransform)transform;

        public void Set(int v, string display = null, bool popIfChanged = true)
        {
            bool changed = v != value;
            value = v;
            text.Text = display ?? v.ToString();
            group.alpha = v > 0 ? 1f : 0.28f;
            if (changed && popIfChanged && v > 0) pop.Pop(0.3f);
        }
    }
}
