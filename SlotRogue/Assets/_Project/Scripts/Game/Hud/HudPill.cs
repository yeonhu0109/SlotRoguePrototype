using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.Game
{
    /// <summary>작은 픽셀 알약 + 글자 (상태효과 칩). 알약 스프라이트는 흰 테두리·회색 속이라 color로 틴트하면 테두리=색, 속=색×0.2.</summary>
    public sealed class HudPill : MonoBehaviour
    {
        [SerializeField] Image background;
        [SerializeField] HudLabel label;
        [SerializeField] HudPop pop;

        public RectTransform Rect => (RectTransform)transform;
        public HudLabel Label => label;
        public Image Background => background;
        public HudPop Pop => pop;
    }
}
