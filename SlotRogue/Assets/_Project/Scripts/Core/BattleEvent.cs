namespace SlotRogue.Core
{
    /// <summary>
    /// 전투 중 일어난 일. 연출(애니메이션) 트리거용이며, 로직은 이 이벤트에 의존하지 않는다.
    /// 각 필드의 의미는 <see cref="BattleEventType"/> 주석 참고.
    /// </summary>
    public enum BattleEventType
    {
        TurnStarted,        // Value = 턴 번호
        Spun,               // 기본 스핀 완료 (그리드는 Battle.Slot)
        Rerolled,           // 리롤 완료. Value = 남은 칩
        Collected,          // 정산. Amount = 당첨 라인 수 (결과는 Battle.LastResults). 이후 CardGained 등이 이어짐
        CardGained,         // Card, Index = 손패 내 위치
        CardOverflowed,     // Card (핸드 초과로 칩 환전)
        JackpotGaugeChanged,// Value = 게이지
        Jackpot,            // Amount = 강화된 장수
        ChipsChanged,       // Amount = 변화량, Value = 현재 칩
        CardPlayed,         // Card, Index = 사용 직전 손패 위치
        CardCopied,         // Card = 복제된 카드, Index = 손패 내 위치
        GambleFailed,       // Card
        EnemyDamaged,       // Amount = HP 감소, Absorbed = 방어 흡수, Value = 적 HP
        EnemyBlockChanged,  // Value = 적 방어
        EnemyStrengthGained,// Amount = 증가량, Value = 현재 판돈(공격력)
        EnemyActing,        // 적 행동 시작. Amount = 공격 피해(무력화 전, 0이면 비공격)
        AttackNegated,      // 룰 개변으로 공격 무력화
        PlayerDamaged,      // Amount = HP 감소, Absorbed = 방어 흡수, Value = 내 HP, IsSelf = 자해 여부
        PlayerBlockChanged, // Value = 내 방어
        CardBurned,         // Card, Index = 소각 직전 손패 위치
        BattleWon,
        BattleLost,
    }

    public readonly struct BattleEvent
    {
        public readonly BattleEventType Type;
        public readonly int Amount;
        public readonly int Absorbed;
        public readonly int Value;
        public readonly int Index;
        public readonly bool IsSelf;
        public readonly CardDef Card;

        public BattleEvent(BattleEventType type, int amount = 0, int absorbed = 0, int value = 0,
            int index = -1, bool isSelf = false, CardDef card = null)
        {
            Type = type;
            Amount = amount;
            Absorbed = absorbed;
            Value = value;
            Index = index;
            IsSelf = isSelf;
            Card = card;
        }

        public override string ToString() => $"{Type}(amt={Amount}, abs={Absorbed}, val={Value}, idx={Index}, card={Card?.Name})";
    }
}
