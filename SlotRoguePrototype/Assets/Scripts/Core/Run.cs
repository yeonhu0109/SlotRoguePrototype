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

        /// <summary>보유 유물 (상점에서 구매).</summary>
        public List<RelicType> Relics { get; } = new List<RelicType>();
        /// <summary>강화된 심볼: 2매치여도 강화 카드를 준다.</summary>
        public HashSet<SymbolType> UpgradedSymbols { get; } = new HashSet<SymbolType>();

        public bool HasRelic(RelicType r) => Relics.Contains(r);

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

    public enum RunPhase { Battle, Shop, Victory, Defeat }

    /// <summary>3연전 런. 전투 승리 → 칩 보상 + 상점(유물·심볼 추가/강화/제거) → 다음 층.</summary>
    public sealed class Run
    {
        public const int RewardHeal = 10;
        public const int CopiesPerReward = 2;
        public const int MinPoolSize = 6;
        public const int WinChipsBase = 8;
        public const int WinChipsPerFloor = 4;

        readonly IRandom rng;

        public PlayerState Player { get; }
        public Battle Battle { get; private set; }
        public int Floor { get; private set; }
        public RunPhase Phase { get; private set; }
        /// <summary>현재 상점. Shop 페이즈에서만 유효.</summary>
        public Shop Shop { get; private set; }
        /// <summary>직전 승리로 받은 칩.</summary>
        public int LastWinChips { get; private set; }

        public static int WinChips(int floor) => WinChipsBase + WinChipsPerFloor * floor;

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
                if (Player.HasRelic(RelicType.BloodRing))
                    Player.Hp = System.Math.Min(Player.MaxHp, Player.Hp + RelicDatabase.BloodRingHeal);
                if (Floor >= EnemyRoster.Count - 1) Phase = RunPhase.Victory;
                else
                {
                    LastWinChips = WinChips(Floor);
                    Player.Chips += LastWinChips;
                    Shop = new Shop(Player, rng);
                    Phase = RunPhase.Shop;
                }
            }
        }

        public bool CanRemove(SymbolType s) => Player.Pool.Count > MinPoolSize && Player.Pool.Contains(s);

        public bool CanBuy(int index)
        {
            if (Phase != RunPhase.Shop || index < 0 || index >= Shop.Items.Count) return false;
            var item = Shop.Items[index];
            if (item.Sold || Player.Chips < item.Price) return false;
            switch (item.Kind)
            {
                case ShopItemKind.Relic: return !Player.HasRelic(item.Relic);
                case ShopItemKind.UpgradeSymbol: return !Player.UpgradedSymbols.Contains(item.Symbol);
                case ShopItemKind.RemoveSymbol: return CanRemove(item.Symbol);
                default: return true;
            }
        }

        public bool Buy(int index)
        {
            if (!CanBuy(index)) return false;
            var item = Shop.Items[index];
            Player.Chips -= item.Price;
            item.Sold = true;
            switch (item.Kind)
            {
                case ShopItemKind.Relic: Player.Relics.Add(item.Relic); break;
                case ShopItemKind.AddSymbol: PlayerState.AddCopies(Player.Pool, item.Symbol, CopiesPerReward); break;
                case ShopItemKind.UpgradeSymbol: Player.UpgradedSymbols.Add(item.Symbol); break;
                case ShopItemKind.RemoveSymbol: Player.Pool.Remove(item.Symbol); break;
            }
            return true;
        }

        /// <summary>상점을 떠나 다음 층 전투를 시작한다.</summary>
        public void LeaveShop()
        {
            if (Phase == RunPhase.Shop) NextFloor();
        }

        void NextFloor()
        {
            Player.Hp = System.Math.Min(Player.MaxHp, Player.Hp + RewardHeal);
            Shop = null;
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
