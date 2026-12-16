using TMPro;
using UnityEngine;

namespace SlotRogue.Game
{
    /// <summary>
    /// 슬롯 글자 연출 ("꽝", "JACKPOT!") 프리팹(Prefabs/Slot/SlotFxText). Stage.FxLayer에 잠깐 만들었다 지운다.
    /// 픽셀 비트맵 폰트는 TMP 외곽선을 못 쓰므로 검은 그림자 글자(shadow, 6단위 오프셋)를 뒤에 겹친다.
    /// </summary>
    public sealed class SlotFxText : MonoBehaviour
    {
        [SerializeField] TMP_Text text;
        [SerializeField] TMP_Text shadow;
        [SerializeField, Range(0f, 1f)] float shadowAlpha = 0.85f;

        public RectTransform Rect => (RectTransform)transform;

        public void Setup(string content, float size, Color color)
        {
            text.text = shadow.text = content;
            text.fontSize = shadow.fontSize = size;
            SetColor(color);
        }

        public void SetColor(Color color)
        {
            text.color = color;
            shadow.color = new Color(0f, 0f, 0f, shadowAlpha * color.a);
        }
    }
}
