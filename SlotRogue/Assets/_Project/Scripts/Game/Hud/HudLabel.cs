using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

namespace SlotRogue.Game
{
    /// <summary>
    /// 픽셀 폰트 라벨 = 글자(Face) + 아래-오른쪽으로 폰트 1픽셀 밀린 검은 그림자(Shadow) 두 TMP.
    /// (Galmuri11은 래스터 비트맵 폰트라 TMP 언더레이를 쓸 수 없고, uGUI Shadow 효과는 TMP에 적용되지 않는다.)
    /// 그림자는 색 태그를 뺀 같은 글자. 코드는 Text/Color만 쓰면 둘 다 맞춰진다. 손패 카드도 이 라벨을 쓴다.
    /// </summary>
    public sealed class HudLabel : MonoBehaviour
    {
        [SerializeField] TextMeshProUGUI face;
        [Tooltip("없으면 그림자 없이 글자만")]
        [SerializeField] TextMeshProUGUI shadow;
        [SerializeField, Range(0f, 1f)] float shadowAlpha = 0.9f;

        static readonly Regex ColorTag = new Regex("</?color[^>]*>", RegexOptions.Compiled);

        public TextMeshProUGUI Face => face;
        public RectTransform Rect => (RectTransform)transform;

        public string Text
        {
            get => face.text;
            set
            {
                if (face.text == value) return;
                face.text = value;
                if (shadow != null) shadow.text = ColorTag.Replace(value ?? "", "");
            }
        }

        public Color Color
        {
            get => face.color;
            set
            {
                face.color = value;
                if (shadow != null) shadow.color = new Color(0f, 0f, 0f, shadowAlpha * value.a);
            }
        }

        /// <summary>글자 크기 (글자·그림자 모두).</summary>
        public float FontSize
        {
            get => face.fontSize;
            set
            {
                face.fontSize = value;
                if (shadow != null) shadow.fontSize = value;
            }
        }

        /// <summary>글자 폭 (상태 칩 너비 계산용).</summary>
        public float PreferredWidth => face.GetPreferredValues(face.text).x;
    }
}
