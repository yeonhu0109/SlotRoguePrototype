using System.Collections.Generic;

namespace SlotRogue.Core
{
    /// <summary>지속 효과 유물. 효과는 Battle/Run의 해당 지점에서 보유 여부로 적용한다.</summary>
    public enum RelicType
    {
        LuckyCoin,       // 행운의 동전: 3매치 라인마다 칩 +2
        AmmoBelt,        // 탄약 벨트: 공격 카드 피해 +2
        SteelVest,       // 강철 조끼: 전투 시작 시 방어 8
        RegularCustomer, // 단골 손님: 턴마다 첫 리롤 무료
        JackpotLamp,     // 잭팟 램프: 3매치 라인마다 잭팟 게이지 +1 추가
        BloodRing,       // 핏빛 반지: 전투 승리 시 체력 +6
    }

    public sealed class RelicDef
    {
        public RelicType Type { get; }
        public string Name { get; }
        public string Description { get; }
        public int Price { get; }

        public RelicDef(RelicType type, string name, string description, int price)
        {
            Type = type;
            Name = name;
            Description = description;
            Price = price;
        }
    }

    public static class RelicDatabase
    {
        public const int LuckyCoinChips = 2;
        public const int AmmoBeltDamage = 2;
        public const int SteelVestBlock = 8;
        public const int BloodRingHeal = 6;

        static readonly Dictionary<RelicType, RelicDef> defs = new Dictionary<RelicType, RelicDef>
        {
            { RelicType.LuckyCoin, new RelicDef(RelicType.LuckyCoin, "행운의 동전", $"3매치 라인마다 칩 +{LuckyCoinChips}", 10) },
            { RelicType.AmmoBelt, new RelicDef(RelicType.AmmoBelt, "탄약 벨트", $"공격 카드 피해 +{AmmoBeltDamage}", 12) },
            { RelicType.SteelVest, new RelicDef(RelicType.SteelVest, "강철 조끼", $"전투 시작 시 방어 {SteelVestBlock}", 8) },
            { RelicType.RegularCustomer, new RelicDef(RelicType.RegularCustomer, "단골 손님", "턴마다 첫 리롤 무료", 10) },
            { RelicType.JackpotLamp, new RelicDef(RelicType.JackpotLamp, "잭팟 램프", "3매치 라인마다 잭팟 게이지 +1 추가", 9) },
            { RelicType.BloodRing, new RelicDef(RelicType.BloodRing, "핏빛 반지", $"전투 승리 시 체력 +{BloodRingHeal}", 8) },
        };

        public static RelicDef Get(RelicType type) => defs[type];
    }

    public enum ShopItemKind { Relic, AddSymbol, UpgradeSymbol, RemoveSymbol }

    public sealed class ShopItem
    {
        public const int AddPrice = 4;
        public const int UpgradePrice = 6;
        public const int RemovePrice = 3;

        public ShopItemKind Kind { get; }
        public RelicType Relic { get; }
        public SymbolType Symbol { get; }
        public int Price { get; }
        public bool Sold { get; internal set; }

        ShopItem(ShopItemKind kind, RelicType relic, SymbolType symbol, int price)
        {
            Kind = kind;
            Relic = relic;
            Symbol = symbol;
            Price = price;
        }

        public static ShopItem ForRelic(RelicType r) => new ShopItem(ShopItemKind.Relic, r, default, RelicDatabase.Get(r).Price);
        public static ShopItem ForAdd(SymbolType s) => new ShopItem(ShopItemKind.AddSymbol, default, s, AddPrice);
        public static ShopItem ForUpgrade(SymbolType s) => new ShopItem(ShopItemKind.UpgradeSymbol, default, s, UpgradePrice);
        public static ShopItem ForRemove(SymbolType s) => new ShopItem(ShopItemKind.RemoveSymbol, default, s, RemovePrice);

        /// <summary>진열대 표시용 이름.</summary>
        public string Title
        {
            get
            {
                switch (Kind)
                {
                    case ShopItemKind.Relic: return RelicDatabase.Get(Relic).Name;
                    case ShopItemKind.AddSymbol: return $"{CardDatabase.Get(Symbol, false).Name} 심볼 추가";
                    case ShopItemKind.UpgradeSymbol: return $"{CardDatabase.Get(Symbol, false).Name} 심볼 강화";
                    default: return $"{CardDatabase.Get(Symbol, false).Name} 심볼 제거";
                }
            }
        }

        public string Description
        {
            get
            {
                switch (Kind)
                {
                    case ShopItemKind.Relic: return RelicDatabase.Get(Relic).Description;
                    case ShopItemKind.AddSymbol: return $"릴에 {Run.CopiesPerReward}개 추가";
                    case ShopItemKind.UpgradeSymbol: return "2매치여도 강화 카드를 받음";
                    default: return "릴에서 1개 제거";
                }
            }
        }
    }

    /// <summary>전투 사이 상점. 방문마다 새로 진열한다: 유물 3, 심볼 추가 2, 심볼 강화 1, 심볼 제거 1.</summary>
    public sealed class Shop
    {
        public const int RelicSlots = 3;
        public const int AddSlots = 2;

        readonly List<ShopItem> items = new List<ShopItem>();
        public IReadOnlyList<ShopItem> Items => items;

        internal Shop(PlayerState player, IRandom rng)
        {
            var relics = new List<RelicType>();
            foreach (RelicType r in System.Enum.GetValues(typeof(RelicType)))
                if (!player.Relics.Contains(r)) relics.Add(r);
            for (int i = 0; i < RelicSlots && relics.Count > 0; i++)
                items.Add(ShopItem.ForRelic(TakeRandom(relics, rng)));

            var symbols = new List<SymbolType>((SymbolType[])System.Enum.GetValues(typeof(SymbolType)));
            for (int i = 0; i < AddSlots && symbols.Count > 0; i++)
                items.Add(ShopItem.ForAdd(TakeRandom(symbols, rng)));

            var upgradable = new List<SymbolType>();
            foreach (var s in DistinctPool(player))
                if (!player.UpgradedSymbols.Contains(s)) upgradable.Add(s);
            if (upgradable.Count > 0) items.Add(ShopItem.ForUpgrade(TakeRandom(upgradable, rng)));

            var removable = DistinctPool(player);
            if (removable.Count > 0) items.Add(ShopItem.ForRemove(TakeRandom(removable, rng)));
        }

        static List<SymbolType> DistinctPool(PlayerState player)
        {
            var list = new List<SymbolType>();
            foreach (var s in player.Pool) if (!list.Contains(s)) list.Add(s);
            return list;
        }

        static T TakeRandom<T>(List<T> list, IRandom rng)
        {
            int i = rng.Next(list.Count);
            var v = list[i];
            list.RemoveAt(i);
            return v;
        }
    }
}
