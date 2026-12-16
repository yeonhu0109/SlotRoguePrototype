using System.Collections.Generic;

namespace SlotRogue.Core
{
    public readonly struct LineResult
    {
        public readonly int LineIndex;
        public readonly SymbolType Symbol;
        public readonly int Count; // 2 또는 3

        public LineResult(int lineIndex, SymbolType symbol, int count)
        {
            LineIndex = lineIndex;
            Symbol = symbol;
            Count = count;
        }
    }

    public static class PaylineEvaluator
    {
        /// <summary>
        /// 각 페이라인 = 릴별 행 인덱스. 지금은 가로 3라인만 활성.
        /// 대각선 해금 시 {0,1,2}, {2,1,0}을 추가하면 된다.
        /// </summary>
        public static readonly int[][] Lines =
        {
            new[] { 0, 0, 0 },
            new[] { 1, 1, 1 },
            new[] { 2, 2, 2 },
        };

        public static List<LineResult> Evaluate(SlotMachine slot)
        {
            var results = new List<LineResult>();
            for (int i = 0; i < Lines.Length; i++)
            {
                var line = Lines[i];
                var a = slot.Get(line[0], 0);
                var b = slot.Get(line[1], 1);
                var c = slot.Get(line[2], 2);

                // 2매치 규칙(프로토타입): 3칸 중 아무 2칸이 같으면 인정
                if (a == b && b == c) results.Add(new LineResult(i, a, 3));
                else if (a == b || a == c) results.Add(new LineResult(i, a, 2));
                else if (b == c) results.Add(new LineResult(i, b, 2));
            }
            return results;
        }
    }
}
