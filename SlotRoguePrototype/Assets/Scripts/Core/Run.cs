using System.Collections.Generic;
using System.Text;

namespace SlotRogue.Core
{
    public sealed class PlayerState
    {
        public int MaxHp { get; set; } = 60;
        public int Hp { get; set; }
        public int Chips { get; set; }
        public int RerollTokens { get; set; }

        /// <summary>릴에 장착된 심볼 풀(= 덱). 중복 수가 곧 등장 가중치.</summary>
        public List<SymbolType> Pool { get; } = new List<SymbolType>();

        public static PlayerState CreateDefault()
        {
            var p = new PlayerState { Chips = 3 };
            p.Hp = p.MaxHp;
            // 시작 풀은 4종으로 압축해 매치율을 확보한다 (라인당 2매치 이상 약 60%).
            AddCopies(p.Pool, SymbolType.Revolver, 4);
            AddCopies(p.Pool, SymbolType.SteelChip, 4);
            AddCopies(p.Pool, SymbolType.GoldenChip, 2);
            AddCopies(p.Pool, SymbolType.BloodKnife, 2);
            AddCopies(p.Pool, SymbolType.Joker, 1);
            return p;
        }

        internal static void AddCopies(List<SymbolType> pool, SymbolType s, int n)
        {
            for (int i = 0; i < n; i++) pool.Add(s);
        }

        public int CountOf(SymbolType s)
        {
            int n = 0;
            foreach (var x in Pool) if (x == s) n++;
            return n;
        }
    }

    /// <summary>적 행동 의도. 여러 필드를 조합할 수 있다 (예: 공격 + 소각).</summary>
    public readonly struct Intent
    {
        public readonly int Damage;
        public readonly int Block;
        public readonly int Strength; // 판돈 올리기: 이후 공격력 증가
        public readonly int Burn;     // 손패 무작위 소각

        public Intent(int damage = 0, int block = 0, int strength = 0, int burn = 0)
        {
            Damage = damage;
            Block = block;
            Strength = strength;
            Burn = burn;
        }

        public string Describe(int currentStrength)
        {
            var sb = new StringBuilder();
            void Add(string s) { if (sb.Length > 0) sb.Append(" + "); sb.Append(s); }
            if (Damage > 0) Add($"공격 {Damage + currentStrength}");
            if (Block > 0) Add($"방어 {Block}");
            if (Strength > 0) Add($"판돈 올리기(공격력 +{Strength})");
            if (Burn > 0) Add($"손패 소각 {Burn}장");
            return sb.ToString();
        }
    }

    public sealed class Enemy
    {
        readonly Intent[] pattern;
        int index;

        public string Name { get; }
        public int MaxHp { get; }
        public int Hp { get; internal set; }
        public int Block { get; internal set; }
        public int Strength { get; internal set; }

        public Enemy(string name, int maxHp, params Intent[] pattern)
        {
            Name = name;
            MaxHp = maxHp;
            Hp = maxHp;
            this.pattern = pattern;
        }

        public Intent CurrentIntent => pattern[index % pattern.Length];
        internal void Advance() => index++;
    }

    public static class EnemyRoster
    {
        public const int Count = 3;

        public static Enemy Create(int floor)
        {
            switch (floor)
            {
                case 0:
                    return new Enemy("취한 도박꾼", 40,
                        new Intent(damage: 7),
                        new Intent(damage: 4, block: 6),
                        new Intent(damage: 9));
                case 1:
                    return new Enemy("카드 카운터", 55,
                        new Intent(damage: 8),
                        new Intent(damage: 5, burn: 1),
                        new Intent(strength: 2, block: 8),
                        new Intent(damage: 12));
                default:
                    return new Enemy("심연의 딜러", 90,
                        new Intent(strength: 3, block: 10),
                        new Intent(damage: 10),
                        new Intent(damage: 6, burn: 2),
                        new Intent(damage: 16));
            }
        }
    }

    public enum RunPhase { Battle, Reward, Victory, Defeat }

    /// <summary>3연전 런. 전투 승리 시 보상: 심볼 추가(×2) / 심볼 1개 제거 / 건너뛰기.</summary>
    public sealed class Run
    {
        public const int RewardHeal = 10;
        public const int CopiesPerReward = 2;
        public const int MinPoolSize = 6;

        readonly IRandom rng;
        readonly List<SymbolType> rewardChoices = new List<SymbolType>();

        public PlayerState Player { get; }
        public Battle Battle { get; private set; }
        public int Floor { get; private set; }
        public RunPhase Phase { get; private set; }
        public IReadOnlyList<SymbolType> RewardChoices => rewardChoices;

        public Run(IRandom rng)
        {
            this.rng = rng;
            Player = PlayerState.CreateDefault();
            StartBattle();
        }

        /// <summary>전투 상태를 확인해 런 페이즈를 갱신한다. 전투 행동 후 호출.</summary>
        public void Refresh()
        {
            if (Phase != RunPhase.Battle) return;
            if (Battle.Phase == BattlePhase.Lost) Phase = RunPhase.Defeat;
            else if (Battle.Phase == BattlePhase.Won)
            {
                if (Floor >= EnemyRoster.Count - 1) Phase = RunPhase.Victory;
                else
                {
                    Phase = RunPhase.Reward;
                    RollRewards();
                }
            }
        }

        public bool CanRemove(SymbolType s) => Phase == RunPhase.Reward && Player.Pool.Count > MinPoolSize && Player.Pool.Contains(s);

        public void TakeSymbol(SymbolType s)
        {
            if (Phase != RunPhase.Reward || !rewardChoices.Contains(s)) return;
            PlayerState.AddCopies(Player.Pool, s, CopiesPerReward);
            NextFloor();
        }

        public void RemoveSymbol(SymbolType s)
        {
            if (!CanRemove(s)) return;
            Player.Pool.Remove(s);
            NextFloor();
        }

        public void SkipReward()
        {
            if (Phase == RunPhase.Reward) NextFloor();
        }

        void RollRewards()
        {
            rewardChoices.Clear();
            var all = new List<SymbolType>((SymbolType[])System.Enum.GetValues(typeof(SymbolType)));
            for (int i = 0; i < 3 && all.Count > 0; i++)
            {
                int idx = rng.Next(all.Count);
                rewardChoices.Add(all[idx]);
                all.RemoveAt(idx);
            }
        }

        void NextFloor()
        {
            Player.Hp = System.Math.Min(Player.MaxHp, Player.Hp + RewardHeal);
            Floor++;
            StartBattle();
        }

        void StartBattle()
        {
            Battle = new Battle(Player, EnemyRoster.Create(Floor), rng);
            Phase = RunPhase.Battle;
        }
    }
}
