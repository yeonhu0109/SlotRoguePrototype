using System.Collections.Generic;

namespace SlotRogue.Core
{
    /// <summary>정산 결과 미리보기. <see cref="Battle.PreviewCollect"/>가 만든다.</summary>
    public sealed class CollectPreview
    {
        /// <summary>당첨 라인 (행 순서).</summary>
        public IReadOnlyList<LineResult> Lines { get; }

        /// <summary>라인별로 받을 카드. Cards[i]는 Lines[i]의 보상.</summary>
        public IReadOnlyList<CardDef> Cards { get; }

        /// <summary>손패에 들어가는 장수. 앞에서부터 이만큼 들어가고 나머지는 1장당 칩 +1로 바뀐다.</summary>
        public int CardsThatFit { get; }

        /// <summary>여러 라인 동시 적중 보너스 칩 (손패 초과 환전분 제외).</summary>
        public int BonusChips { get; }

        public int GaugeGain { get; }
        public bool Jackpot { get; }

        public int OverflowCount => Cards.Count - CardsThatFit;
        public bool IsMiss => Lines.Count == 0;

        internal CollectPreview(IReadOnlyList<LineResult> lines, IReadOnlyList<CardDef> cards, int cardsThatFit,
            int bonusChips, int gaugeGain, bool jackpot)
        {
            Lines = lines;
            Cards = cards;
            CardsThatFit = cardsThatFit;
            BonusChips = bonusChips;
            GaugeGain = gaugeGain;
            Jackpot = jackpot;
        }
    }
}
