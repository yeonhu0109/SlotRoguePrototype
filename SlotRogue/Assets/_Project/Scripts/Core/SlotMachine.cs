using System;
using System.Collections.Generic;

namespace SlotRogue.Core
{
    public interface IRandom
    {
        int Next(int maxExclusive);
        double NextDouble();
    }

    public sealed class SystemRandom : IRandom
    {
        readonly Random random;
        public SystemRandom(int? seed = null) => random = seed.HasValue ? new Random(seed.Value) : new Random();
        public int Next(int maxExclusive) => random.Next(maxExclusive);
        public double NextDouble() => random.NextDouble();
    }

    /// <summary>3릴 × 3행 그리드. 각 칸은 심볼 풀(=덱)에서 가중 랜덤으로 뽑는다.</summary>
    public sealed class SlotMachine
    {
        public const int Reels = 3;
        public const int Rows = 3;

        readonly SymbolType[,] grid = new SymbolType[Rows, Reels];

        public SymbolType Get(int row, int reel) => grid[row, reel];

        /// <summary>그리드 전체를 다시 굴린다.</summary>
        public void Spin(IReadOnlyList<SymbolType> pool, IRandom rng)
        {
            if (pool.Count == 0) throw new InvalidOperationException("심볼 풀이 비어 있습니다.");
            for (int reel = 0; reel < Reels; reel++)
                for (int row = 0; row < Rows; row++)
                    grid[row, reel] = pool[rng.Next(pool.Count)];
        }

        /// <summary>테스트/디버그용: 행 단위로 그리드를 지정한다.</summary>
        public void SetRow(int row, SymbolType reel0, SymbolType reel1, SymbolType reel2)
        {
            grid[row, 0] = reel0;
            grid[row, 1] = reel1;
            grid[row, 2] = reel2;
        }
    }
}
