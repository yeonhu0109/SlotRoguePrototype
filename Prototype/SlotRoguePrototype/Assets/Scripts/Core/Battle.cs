using System;
using System.Collections.Generic;

namespace SlotRogue.Core
{
    public enum BattlePhase { Spin, Action, Won, Lost }

    /// <summary>
    /// 전투 한 판. 턴 흐름: Spin(스핀 → 리롤 → 정산) → Action(카드 사용) → EndTurn(적 행동) → 다음 턴.
    /// 상태 변화는 <see cref="EventRaised"/>로 알린다 (연출용).
    /// </summary>
    public sealed class Battle
    {
        public const int BaseAp = 3;
        public const int HandLimit = 8;
        public const int RerollChipCost = 2;
        public const int JackpotMax = 4;
        const int LogLimit = 14;

        readonly IRandom rng;
        readonly List<CardDef> hand = new List<CardDef>();
        readonly List<string> log = new List<string>();
        readonly List<LineResult> lastResults = new List<LineResult>();

        /// <summary>연출용 이벤트. 생성자 안의 첫 TurnStarted는 구독 전이므로 전달되지 않는다.</summary>
        public event Action<BattleEvent> EventRaised;

        public PlayerState Player { get; }
        public Enemy Enemy { get; }
        public SlotMachine Slot { get; } = new SlotMachine();

        public IReadOnlyList<CardDef> Hand => hand;
        public IReadOnlyList<string> Log => log;
        public IReadOnlyList<LineResult> LastResults => lastResults;

        public BattlePhase Phase { get; private set; }
        public int Turn { get; private set; }
        public int Ap { get; private set; }
        public int Block { get; private set; }
        public int Thorns { get; private set; }
        public float PendingMultiplier { get; private set; } = 1f;
        public float EnemyWeaken { get; private set; }
        public bool NegateNextAttack { get; private set; }
        public int JackpotGauge { get; private set; }
        public bool HasSpun { get; private set; }
        /// <summary>단골 손님 유물: 이번 턴 무료 리롤이 남았는가.</summary>
        public bool FreeRerollAvailable { get; private set; }
        public bool IsOver => Phase == BattlePhase.Won || Phase == BattlePhase.Lost;

        public Battle(PlayerState player, Enemy enemy, IRandom rng)
        {
            Player = player;
            Enemy = enemy;
            this.rng = rng;
            StartTurn();
            if (Player.HasRelic(RelicType.SteelVest)) Block = RelicDatabase.SteelVestBlock; // 구독 전이라 이벤트 없음
        }

        // ───────────── 스핀 페이즈 ─────────────

        public bool Spin()
        {
            if (Phase != BattlePhase.Spin || HasSpun) return false;
            Slot.Spin(Player.Pool, rng);
            HasSpun = true;
            Raise(new BattleEvent(BattleEventType.Spun));
            return true;
        }

        public bool CanReroll =>
            Phase == BattlePhase.Spin && HasSpun &&
            (FreeRerollAvailable || Player.RerollTokens > 0 || Player.Chips >= RerollChipCost);

        /// <summary>무료 리롤(단골 손님) → 리롤 토큰 → 칩 순서로 소모하고 그리드 전체를 다시 굴린다.</summary>
        public bool Reroll()
        {
            if (!CanReroll) return false;
            if (FreeRerollAvailable) FreeRerollAvailable = false;
            else if (Player.RerollTokens > 0) Player.RerollTokens--;
            else AddChips(-RerollChipCost);
            Slot.Spin(Player.Pool, rng);
            Raise(new BattleEvent(BattleEventType.Rerolled, value: Player.Chips));
            return true;
        }

        /// <summary>
        /// 지금 정산하면 일어날 일(받을 카드·칩·게이지). 상태는 바꾸지 않는다.
        /// <see cref="Collect"/>도 이 계산을 그대로 따르므로 미리보기와 실제 결과는 항상 같다.
        /// </summary>
        public CollectPreview PreviewCollect()
        {
            var lines = PaylineEvaluator.Evaluate(Slot);
            var cards = new List<CardDef>(lines.Count);
            int threeMatches = 0;
            foreach (var r in lines)
            {
                bool three = r.Count >= 3;
                if (three) threeMatches++;
                cards.Add(CardDatabase.Get(r.Symbol, three || Player.UpgradedSymbols.Contains(r.Symbol)));
            }
            int fits = Math.Max(0, Math.Min(cards.Count, HandLimit - hand.Count));
            int bonusChips = lines.Count >= 2 ? lines.Count : 0;
            if (Player.HasRelic(RelicType.LuckyCoin)) bonusChips += RelicDatabase.LuckyCoinChips * threeMatches;
            int gaugeGain = threeMatches + (lines.Count >= 2 ? lines.Count - 1 : 0);
            if (Player.HasRelic(RelicType.JackpotLamp)) gaugeGain += threeMatches;
            bool jackpot = gaugeGain > 0 && JackpotGauge + gaugeGain >= JackpotMax;
            return new CollectPreview(lines, cards, fits, bonusChips, gaugeGain, jackpot);
        }

        /// <summary>현재 그리드를 정산해 카드를 지급하고 액션 페이즈로 넘어간다. 턴당 1회.</summary>
        public bool Collect()
        {
            if (Phase != BattlePhase.Spin || !HasSpun) return false;

            var preview = PreviewCollect();
            lastResults.Clear();
            lastResults.AddRange(preview.Lines);
            int lines = lastResults.Count;
            Phase = BattlePhase.Action;
            Raise(new BattleEvent(BattleEventType.Collected, amount: lines));

            foreach (var card in preview.Cards) AddCardToHand(card);

            if (lines == 0) AddLog("꽝 — 당첨 라인 없음");
            if (preview.BonusChips > 0)
            {
                AddChips(preview.BonusChips);
                AddLog($"보너스 칩 +{preview.BonusChips}");
            }

            if (preview.GaugeGain > 0)
            {
                JackpotGauge += preview.GaugeGain;
                if (preview.Jackpot) JackpotGauge -= JackpotMax;
                Raise(new BattleEvent(BattleEventType.JackpotGaugeChanged, value: JackpotGauge));
                if (preview.Jackpot) TriggerJackpot();
            }
            return true;
        }

        void TriggerJackpot()
        {
            int upgradedCount = 0;
            for (int i = 0; i < hand.Count; i++)
            {
                if (hand[i].Upgraded) continue;
                hand[i] = CardDatabase.Get(hand[i].Symbol, true);
                upgradedCount++;
            }
            AddLog($"★ 잭팟! 손패 {upgradedCount}장 강화");
            Raise(new BattleEvent(BattleEventType.Jackpot, amount: upgradedCount));
        }

        void AddCardToHand(CardDef card)
        {
            if (hand.Count >= HandLimit)
            {
                AddLog($"핸드 초과: {card.Name} → 칩 +1");
                Raise(new BattleEvent(BattleEventType.CardOverflowed, card: card));
                AddChips(1);
                return;
            }
            hand.Add(card);
            AddLog($"획득: {card.Name}");
            Raise(new BattleEvent(BattleEventType.CardGained, index: hand.Count - 1, card: card));
        }

        void AddChips(int delta)
        {
            if (delta == 0) return;
            Player.Chips += delta;
            Raise(new BattleEvent(BattleEventType.ChipsChanged, amount: delta, value: Player.Chips));
        }

        // ───────────── 액션 페이즈 ─────────────

        public bool CanPlay(int index) =>
            Phase == BattlePhase.Action && index >= 0 && index < hand.Count && hand[index].Cost <= Ap;

        /// <summary>조커 계열은 다른 조커를 복제할 수 없다(무한 루프 방지).</summary>
        public static bool IsValidCopyTarget(CardDef card) => card.Symbol != SymbolType.Joker;

        public bool HasCopyTarget(int jokerIndex)
        {
            for (int i = 0; i < hand.Count; i++)
                if (i != jokerIndex && IsValidCopyTarget(hand[i])) return true;
            return false;
        }

        public bool PlayCard(int index, int targetIndex = -1)
        {
            if (!CanPlay(index)) return false;
            var card = hand[index];

            CardDef copyTarget = null;
            if (card.CopiesCard)
            {
                if (targetIndex == index || targetIndex < 0 || targetIndex >= hand.Count) return false;
                copyTarget = hand[targetIndex];
                if (!IsValidCopyTarget(copyTarget)) return false;
            }

            hand.RemoveAt(index);
            Ap -= card.Cost;
            Raise(new BattleEvent(BattleEventType.CardPlayed, index: index, card: card));
            Resolve(card, copyTarget);
            CheckEnd();
            return true;
        }

        void Resolve(CardDef c, CardDef copyTarget)
        {
            AddLog($"▶ {c.Name}");
            if (c.SelfDamage > 0) LoseHp(c.SelfDamage, isSelf: true);
            if (c.Block > 0) SetBlock(Block + c.Block);
            if (c.Thorns > 0) Thorns += c.Thorns;
            if (c.Chips > 0) AddChips(c.Chips);
            if (c.RerollTokens > 0) Player.RerollTokens += c.RerollTokens;
            if (c.ApRefund > 0) Ap += c.ApRefund;
            if (copyTarget != null)
            {
                hand.Add(copyTarget); // 조커를 먼저 제거했으므로 항상 자리가 있다
                AddLog($"  {copyTarget.Name} 복제");
                Raise(new BattleEvent(BattleEventType.CardCopied, index: hand.Count - 1, card: copyTarget));
            }
            if (c.Damage > 0) ResolveAttack(c);
            if (c.Multiplier > 0f) PendingMultiplier *= c.Multiplier;
            if (c.EnemyWeaken > 0f) EnemyWeaken = Math.Max(EnemyWeaken, c.EnemyWeaken);
            if (c.NegateAttack) NegateNextAttack = true;
            for (int i = 0; i < c.Draw; i++)
            {
                var s = Player.Pool[rng.Next(Player.Pool.Count)];
                AddCardToHand(CardDatabase.Get(s, Player.UpgradedSymbols.Contains(s)));
            }
        }

        void ResolveAttack(CardDef c)
        {
            float mult = PendingMultiplier;
            PendingMultiplier = 1f; // 성공/실패와 무관하게 배율은 소모

            if (c.Chance > 0f && rng.NextDouble() >= c.Chance)
            {
                AddLog("  불발!");
                Raise(new BattleEvent(BattleEventType.GambleFailed, card: c));
                LoseHp(c.FailSelfDamage, isSelf: true);
                return;
            }

            int baseDamage = c.Damage + (Player.HasRelic(RelicType.AmmoBelt) ? RelicDatabase.AmmoBeltDamage : 0);
            int dmg = (int)Math.Round(baseDamage * mult, MidpointRounding.AwayFromZero);
            DealDamageToEnemy(dmg);
        }

        void DealDamageToEnemy(int amount)
        {
            int absorbed = Math.Min(Enemy.Block, amount);
            Enemy.Block -= absorbed;
            int hpLoss = Math.Min(Enemy.Hp, amount - absorbed);
            Enemy.Hp -= hpLoss;
            AddLog(absorbed > 0 ? $"  적에게 {amount} 피해 (방어 {absorbed} 흡수)" : $"  적에게 {amount} 피해");
            Raise(new BattleEvent(BattleEventType.EnemyDamaged, amount: hpLoss, absorbed: absorbed, value: Enemy.Hp));
        }

        /// <summary>방어를 무시하는 HP 감소 (자해 등).</summary>
        void LoseHp(int amount, bool isSelf)
        {
            int loss = Math.Min(Player.Hp, amount);
            Player.Hp -= loss;
            AddLog($"  {(isSelf ? "자해" : "피격")}: HP -{amount}");
            Raise(new BattleEvent(BattleEventType.PlayerDamaged, amount: loss, value: Player.Hp, isSelf: isSelf));
        }

        void SetBlock(int value)
        {
            if (Block == value) return;
            Block = value;
            Raise(new BattleEvent(BattleEventType.PlayerBlockChanged, value: Block));
        }

        // ───────────── 적 턴 / 턴 종료 ─────────────

        /// <summary>UI 표시용: 이번 턴 적 공격이 실제로 들어올 피해량(방어 적용 전).</summary>
        public int PreviewEnemyDamage()
        {
            var intent = Enemy.CurrentIntent;
            if (intent.Damage <= 0) return 0;
            if (NegateNextAttack) return 0;
            return RawEnemyDamage(intent);
        }

        int RawEnemyDamage(Intent intent) =>
            (int)Math.Round((intent.Damage + Enemy.Strength) * (1f - EnemyWeaken), MidpointRounding.AwayFromZero);

        public bool EndTurn()
        {
            if (Phase != BattlePhase.Action) return false;
            EnemyAct();
            if (CheckEnd()) return true;
            StartTurn();
            return true;
        }

        void EnemyAct()
        {
            var intent = Enemy.CurrentIntent;
            if (Enemy.Block != 0)
            {
                Enemy.Block = 0;
                Raise(new BattleEvent(BattleEventType.EnemyBlockChanged, value: 0));
            }
            AddLog($"[{Enemy.Name}] {intent.Describe(Enemy.Strength)}");
            Raise(new BattleEvent(BattleEventType.EnemyActing, amount: intent.Damage > 0 ? RawEnemyDamage(intent) : 0));

            if (intent.Damage > 0)
            {
                if (NegateNextAttack)
                {
                    NegateNextAttack = false;
                    AddLog("  룰 개변: 공격 무력화!");
                    Raise(new BattleEvent(BattleEventType.AttackNegated));
                }
                else
                {
                    int dmg = RawEnemyDamage(intent);
                    int absorbed = Math.Min(Block, dmg);
                    if (absorbed > 0) SetBlock(Block - absorbed);
                    int loss = Math.Min(Player.Hp, dmg - absorbed);
                    Player.Hp -= loss;
                    AddLog(loss > 0 ? $"  피격: HP -{loss}" : $"  방어로 {absorbed} 전부 막음");
                    Raise(new BattleEvent(BattleEventType.PlayerDamaged, amount: loss, absorbed: absorbed, value: Player.Hp));
                    if (Thorns > 0)
                    {
                        AddLog("  반격!");
                        DealDamageToEnemy(Thorns);
                    }
                }
            }

            if (intent.Block > 0)
            {
                Enemy.Block += intent.Block;
                Raise(new BattleEvent(BattleEventType.EnemyBlockChanged, value: Enemy.Block));
            }
            if (intent.Strength > 0)
            {
                Enemy.Strength += intent.Strength;
                Raise(new BattleEvent(BattleEventType.EnemyStrengthGained, amount: intent.Strength, value: Enemy.Strength));
            }
            for (int i = 0; i < intent.Burn && hand.Count > 0; i++)
            {
                int idx = rng.Next(hand.Count);
                var burned = hand[idx];
                AddLog($"  손패 소각: {burned.Name}");
                hand.RemoveAt(idx);
                Raise(new BattleEvent(BattleEventType.CardBurned, index: idx, card: burned));
            }

            Enemy.Advance();
        }

        void StartTurn()
        {
            Turn++;
            Ap = BaseAp;
            SetBlock(0);
            Thorns = 0;
            EnemyWeaken = 0f;
            HasSpun = false;
            FreeRerollAvailable = Player.HasRelic(RelicType.RegularCustomer);
            lastResults.Clear();
            Phase = BattlePhase.Spin;
            AddLog($"── {Turn}턴 ──");
            Raise(new BattleEvent(BattleEventType.TurnStarted, value: Turn));
        }

        bool CheckEnd()
        {
            if (Phase == BattlePhase.Won || Phase == BattlePhase.Lost) return true;
            if (Player.Hp <= 0)
            {
                Phase = BattlePhase.Lost;
                AddLog("패배...");
                Raise(new BattleEvent(BattleEventType.BattleLost));
                return true;
            }
            if (Enemy.Hp <= 0)
            {
                Phase = BattlePhase.Won;
                AddLog($"{Enemy.Name} 격파!");
                Raise(new BattleEvent(BattleEventType.BattleWon));
                return true;
            }
            return false;
        }

        void Raise(BattleEvent e) => EventRaised?.Invoke(e);

        void AddLog(string line)
        {
            log.Add(line);
            if (log.Count > LogLimit) log.RemoveAt(0);
        }
    }
}
