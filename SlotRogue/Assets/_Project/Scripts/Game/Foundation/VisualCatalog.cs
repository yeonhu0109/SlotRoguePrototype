using System;
using SlotRogue.Core;
using UnityEngine;

namespace SlotRogue.Game
{
    /// <summary>
    /// 게임 데이터의 표시용 정보 (Data/VisualCatalog.asset). 심볼 아이콘·색, 유물 아이콘, 딜러 스프라이트·층별 모습.
    /// 외부 에셋(ThirdParty, 로컬 전용)을 가리키는 항목은 저장소를 새로 받으면 비어 있을 수 있다 →
    /// 아이콘은 <see cref="SymbolIcon"/>이 기본 아이콘(Art/Icons/Symbols)으로 대체한다.
    /// </summary>
    [CreateAssetMenu(menuName = "SlotRogue/Visual Catalog", fileName = "VisualCatalog")]
    public sealed class VisualCatalog : ScriptableObject
    {
        [Serializable]
        public struct SymbolEntry
        {
            public SymbolType Symbol;
            [Tooltip("외부 에셋 아이콘 (있으면 우선)")] public Sprite Icon;
            [Tooltip("기본 아이콘 (코드로 그려 구운 18×18 PNG)")] public Sprite FallbackIcon;
            public Color Color;
        }

        [Serializable]
        public struct RelicEntry
        {
            public RelicType Relic;
            public Sprite Icon;
        }

        [Serializable]
        public struct DealerFloor
        {
            [Tooltip("메모용 이름 (예: 취한 도박꾼)")] public string Label;
            public Color Tint;
            [Tooltip("심연의 딜러: 빨간 눈")] public bool RedEyes;
            [Tooltip("이 층 전용 딜러 프레임 (0 = 입 다문 기본). 비어 있으면 공용 프레임 + 색조")] public Sprite[] Frames;
        }

        [SerializeField] SymbolEntry[] symbols = Array.Empty<SymbolEntry>();
        [SerializeField] RelicEntry[] relics = Array.Empty<RelicEntry>();

        [Header("딜러")]
        [Tooltip("말하는 프레임 (0 = 기본)")]
        [SerializeField] Sprite[] dealerFrames = Array.Empty<Sprite>();
        [SerializeField] DealerFloor[] dealerFloors = Array.Empty<DealerFloor>();

        [Header("칩")]
        [Tooltip("칩 더미 스프라이트 (색 4 × 높이 1~4, 색 순서 Navy/Yellow/Red/Blue)")]
        [SerializeField] Sprite[] chipStacks = Array.Empty<Sprite>();

        public Sprite SymbolIcon(SymbolType s)
        {
            foreach (var e in symbols)
                if (e.Symbol == s) return e.Icon != null ? e.Icon : e.FallbackIcon;
            return null;
        }

        public Color SymbolColor(SymbolType s)
        {
            foreach (var e in symbols)
                if (e.Symbol == s) return e.Color;
            return Theme.SymbolColor(s);
        }

        public Sprite RelicIcon(RelicType r)
        {
            foreach (var e in relics)
                if (e.Relic == r) return e.Icon;
            return null;
        }

        public int DealerFrameCount => dealerFrames.Length;
        public Sprite DealerFrame(int i) => dealerFrames.Length == 0 ? null : dealerFrames[Mathf.Clamp(i, 0, dealerFrames.Length - 1)];
        /// <summary>층의 딜러 프레임: 전용 프레임이 있으면 그것, 없으면 공용 프레임. 둘 다 없으면 빈 배열.</summary>
        public Sprite[] DealerFrames(int floor)
        {
            var own = Floor(floor).Frames;
            return own != null && own.Length > 0 ? own : dealerFrames;
        }

        public DealerFloor Floor(int floor) =>
            dealerFloors.Length == 0 ? new DealerFloor { Tint = Color.white } : dealerFloors[Mathf.Clamp(floor, 0, dealerFloors.Length - 1)];

        /// <summary>칩 더미 (color 0~3, height 1~4). 외부 에셋이 없으면 null.</summary>
        public Sprite ChipStack(int color, int height)
        {
            int i = color * 4 + Mathf.Clamp(height, 1, 4) - 1;
            return i >= 0 && i < chipStacks.Length ? chipStacks[i] : null;
        }

#if UNITY_EDITOR
        /// <summary>에디터 설정 도구용.</summary>
        public void EditorSet(SymbolEntry[] s, RelicEntry[] r, Sprite[] frames, DealerFloor[] floors, Sprite[] chips)
        {
            symbols = s;
            if (r != null) relics = r;
            dealerFrames = frames;
            dealerFloors = floors;
            chipStacks = chips;
        }
#endif
    }
}
