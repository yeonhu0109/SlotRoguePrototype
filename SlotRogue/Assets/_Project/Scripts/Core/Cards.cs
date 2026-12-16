using System.Collections.Generic;
using System.Text;

namespace SlotRogue.Core
{
    public enum SymbolType
    {
        Revolver,        // 리볼버 탄환
        SteelChip,       // 강철 칩
        BloodKnife,      // 블러드 나이프
        Joker,           // 조커 카드
        RussianRoulette, // 러시안 룰렛
        GoldenChip,      // 골든 칩
        DoubleDown,      // 더블 다운
        DealerEye,       // 딜러의 눈
    }

    /// <summary>
    /// 카드 정의. 효과는 필드 조합으로 표현하고 Battle.Resolve가 0이 아닌 필드만 적용한다.
    /// </summary>
    public sealed class CardDef
    {
        public SymbolType Symbol { get; internal set; }
        public bool Upgraded { get; internal set; }
        public string Name { get; internal set; }
        public int Cost { get; internal set; } = 1;

        public int Damage { get; internal set; }
        public float Chance { get; internal set; }          // 0이면 확정 공격, 아니면 성공 확률
        public int FailSelfDamage { get; internal set; }    // 도박 실패 시 자해
        public int SelfDamage { get; internal set; }        // 사용 즉시 자해
        public int Block { get; internal set; }
        public int Thorns { get; internal set; }            // 이번 턴 피격 시 반격
        public int Chips { get; internal set; }
        public int RerollTokens { get; internal set; }
        public int ApRefund { get; internal set; }
        public float Multiplier { get; internal set; }      // 다음 공격 배율 (중첩 시 곱연산)
        public float EnemyWeaken { get; internal set; }     // 이번 턴 적 공격 감소율
        public bool NegateAttack { get; internal set; }     // 적의 다음 공격 1회 무력화
        public int Draw { get; internal set; }              // 심볼 풀에서 무작위 기본 카드 획득
        public bool CopiesCard { get; internal set; }       // 손패 1장 복제 (대상 필요)

        public string Description { get; private set; }

        internal CardDef Finish()
        {
            Description = BuildDescription();
            return this;
        }

        string BuildDescription()
        {
            var sb = new StringBuilder();
            void Add(string s) { if (sb.Length > 0) sb.Append(", "); sb.Append(s); }

            if (SelfDamage > 0) Add($"자해 {SelfDamage}");
            if (Damage > 0)
                Add(Chance > 0f ? $"{Chance * 100f:0}% 피해 {Damage} / 실패 시 자해 {FailSelfDamage}" : $"피해 {Damage}");
            if (Block > 0) Add($"방어 {Block}");
            if (Thorns > 0) Add($"반격 {Thorns}");
            if (CopiesCard) Add("손패 1장 복제(조커 제외)");
            if (ApRefund > 0) Add($"AP +{ApRefund}");
            if (Chips > 0) Add($"칩 +{Chips}");
            if (RerollTokens > 0) Add($"리롤 +{RerollTokens}");
            if (Multiplier > 0f) Add($"다음 공격 x{Multiplier:0.#}");
            if (EnemyWeaken > 0f) Add($"적 공격 -{EnemyWeaken * 100f:0}%");
            if (NegateAttack) Add("적 공격 1회 무력화");
            if (Draw > 0) Add($"드로우 {Draw}");
            return sb.ToString();
        }
    }

    public static class CardDatabase
    {
        static readonly Dictionary<(SymbolType, bool), CardDef> Defs = Build();

        public static CardDef Get(SymbolType symbol, bool upgraded) => Defs[(symbol, upgraded)];

        public static string SymbolName(SymbolType s)
        {
            switch (s)
            {
                case SymbolType.Revolver: return "리볼버 탄환";
                case SymbolType.SteelChip: return "강철 칩";
                case SymbolType.BloodKnife: return "블러드 나이프";
                case SymbolType.Joker: return "조커 카드";
                case SymbolType.RussianRoulette: return "러시안 룰렛";
                case SymbolType.GoldenChip: return "골든 칩";
                case SymbolType.DoubleDown: return "더블 다운";
                case SymbolType.DealerEye: return "딜러의 눈";
                default: return s.ToString();
            }
        }

        static Dictionary<(SymbolType, bool), CardDef> Build()
        {
            var list = new[]
            {
                new CardDef { Symbol = SymbolType.Revolver, Name = "단발 사격", Damage = 6 },
                new CardDef { Symbol = SymbolType.Revolver, Upgraded = true, Name = "연발 사격+", Damage = 11 },

                new CardDef { Symbol = SymbolType.SteelChip, Name = "칩 방벽", Block = 7 },
                new CardDef { Symbol = SymbolType.SteelChip, Upgraded = true, Name = "중장 칩+", Block = 13, Thorns = 3 },

                new CardDef { Symbol = SymbolType.BloodKnife, Name = "자해 일격", SelfDamage = 2, Damage = 11 },
                new CardDef { Symbol = SymbolType.BloodKnife, Upgraded = true, Name = "광기 난무+", SelfDamage = 3, Damage = 20 },

                new CardDef { Symbol = SymbolType.Joker, Name = "패 복제", CopiesCard = true },
                new CardDef { Symbol = SymbolType.Joker, Upgraded = true, Name = "이중 복제+", CopiesCard = true, ApRefund = 1 },

                new CardDef { Symbol = SymbolType.RussianRoulette, Name = "도박 발사", Damage = 22, Chance = 0.5f, FailSelfDamage = 6 },
                new CardDef { Symbol = SymbolType.RussianRoulette, Upgraded = true, Name = "확정 러시안+", Damage = 28, Chance = 0.7f, FailSelfDamage = 5 },

                new CardDef { Symbol = SymbolType.GoldenChip, Name = "판돈 확보", Cost = 0, Chips = 3 },
                new CardDef { Symbol = SymbolType.GoldenChip, Upgraded = true, Name = "황금 판돈+", Cost = 0, Chips = 6, RerollTokens = 1 },

                new CardDef { Symbol = SymbolType.DoubleDown, Name = "배수 선언", Multiplier = 1.5f },
                new CardDef { Symbol = SymbolType.DoubleDown, Upgraded = true, Name = "올인 배수+", Multiplier = 2f },

                new CardDef { Symbol = SymbolType.DealerEye, Name = "패 읽기", EnemyWeaken = 0.3f, Draw = 1 },
                new CardDef { Symbol = SymbolType.DealerEye, Upgraded = true, Name = "룰 개변+", NegateAttack = true, Chips = 2 },
            };

            var dict = new Dictionary<(SymbolType, bool), CardDef>();
            foreach (var def in list) dict.Add((def.Symbol, def.Upgraded), def.Finish());
            return dict;
        }
    }
}
