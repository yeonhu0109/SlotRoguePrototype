using System;
using System.Collections.Generic;

namespace SlotRogue.Core
{
    public enum BattlePhase { Spin, Action, Won, Lost }

    /// <summary>
    /// 전투 한 판. 턴 흐름: Spin(스핀 → 리롤 → 정산) → Action(카드 사용) → EndTurn(적 행동) → 다음 턴.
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
        public bool IsOver => Phase == BattlePhase.Won || Phase == BattlePhase.Lost;

        public Battle(PlayerState player, Enemy enemy, IRandom rng)
        {
            Player = player;
            Enemy = enemy;
            this.rng = rng;
            StartTurn();
        }

        // ───────────── 스핀 페이즈 ─────────────

        public bool Spin()
        {
            if (Phase != BattlePhase.Spin || HasSpun) return false;
            Slot.Spin(Player.Pool, rng);
            HasSpun = true;
            return true;
        }

        public bool CanReroll =>
            Phase == BattlePhase.Spin && HasSpun &&
            (Player.RerollTokens > 0 || Player.Chips >= RerollChipCost);

        /// <summary>리롤 토큰이 있으면 토큰을, 없으면 칩을 소모하고 그리드 전체를 다시 굴린다.</summary>
        public bool Reroll()
        {
            if (!CanReroll) return false;
            if (Player.RerollTokens > 0) Player.RerollTokens--;
            else Player.Chips -= RerollChipCost;
            Slot.Spin(Player.Pool, rng);
            return true;
        }

        /// <summary>현재 그리드를 정산해 카드를 지급하고 액션 페이즈로 넘어간다. 턴당 1회.</summary>
        public bool Collect()
        {
            if (Phase != BattlePhase.Spin || !HasSpun) return false;

            lastResults.Clear();
            lastResults.AddRange(PaylineEvaluator.Evaluate(Slot));

            int threeMatches = 0;
            foreach (var r in lastResults)
            {
                bool upgraded = r.Count >= 3;
                if (upgraded) threeMatches++;
                AddCardToHand(CardDatabase.Get(r.Symbol, upgraded));
            }

            int lines = lastResults.Count;
            if (lines == 0) AddLog("꽝 — 당첨 라인 없음");
            int gaugeGain = threeMatches;
            if (lines >= 2)
            {
                Player.Chips += lines;
                gaugeGain += lines - 1;
                AddLog($"{lines}라인 동시 적중! 칩 +{lines}");
            }

            if (gaugeGain > 0)
            {
                JackpotGauge += gaugeGain;
                if (JackpotGauge >= JackpotMax)
                {
                    JackpotGauge -= JackpotMax;
                    TriggerJackpot();
                }
            }

            Phase = BattlePhase.Action;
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
        }

        void AddCardToHand(CardDef card)
        {
            if (hand.Count >= HandLimit)
            {
                Player.Chips += 1;
                AddLog($"핸드 초과: {card.Name} → 칩 +1");
                return;
            }
            hand.Add(card);
            AddLog($"획득: {card.Name}");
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
            Resolve(card, copyTarget);
            CheckEnd();
            return true;
        }

        void Resolve(CardDef c, CardDef copyTarget)
        {
            AddLog($"▶ {c.Name}");
            if (c.SelfDamage > 0) LoseHp(c.SelfDamage, "자해");
            if (c.Block > 0) Block += c.Block;
            if (c.Thorns > 0) Thorns += c.Thorns;
            if (c.Chips > 0) Player.Chips += c.Chips;
            if (c.RerollTokens > 0) Player.RerollTokens += c.RerollTokens;
            if (c.ApRefund > 0) Ap += c.ApRefund;
            if (copyTarget != null)
            {
                hand.Add(copyTarget); // 조커를 먼저 제거했으므로 항상 자리가 있다
                AddLog($"  {copyTarget.Name} 복제");
            }
            if (c.Damage > 0) ResolveAttack(c);
            if (c.Multiplier > 0f) PendingMultiplier *= c.Multiplier;
            if (c.EnemyWeaken > 0f) EnemyWeaken = Math.Max(EnemyWeaken, c.EnemyWeaken);
            if (c.NegateAttack) NegateNextAttack = true;
            for (int i = 0; i < c.Draw; i++)
                AddCardToHand(CardDatabase.Get(Player.Pool[rng.Next(Player.Pool.Count)], false));
        }

        void ResolveAttack(CardDef c)
        {
            float mult = PendingMultiplier;
            PendingMultiplier = 1f; // 성공/실패와 무관하게 배율은 소모

            if (c.Chance > 0f && rng.NextDouble() >= c.Chance)
            {
                AddLog("  불발!");
                LoseHp(c.FailSelfDamage, "자해");
                return;
            }

            int dmg = (int)Math.Round(c.Damage * mult, MidpointRounding.AwayFromZero);
            DealDamageToEnemy(dmg);
        }

        void DealDamageToEnemy(int amount)
        {
            int absorbed = Math.Min(Enemy.Block, amount);
            Enemy.Block -= absorbed;
            Enemy.Hp = Math.Max(0, Enemy.Hp - (amount - absorbed));
            AddLog(absorbed > 0 ? $"  적에게 {amount} 피해 (방어 {absorbed} 흡수)" : $"  적에게 {amount} 피해");
        }

        void LoseHp(int amount, string reason)
        {
            Player.Hp = Math.Max(0, Player.Hp - amount);
            AddLog($"  {reason}: HP -{amount}");
        }

        // ───────────── 적 턴 / 턴 종료 ─────────────

        /// <summary>UI 표시용: 이번 턴 적 공격이 실제로 들어올 피해량(방어 적용 전).</summary>
        public int PreviewEnemyDamage()
        {
            var intent = Enemy.CurrentIntent;
            if (intent.Damage <= 0) return 0;
            if (NegateNextAttack) return 0;
            return (int)Math.Round((intent.Damage + Enemy.Strength) * (1f - EnemyWeaken), MidpointRounding.AwayFromZero);
        }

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
            Enemy.Block = 0;
            AddLog($"[{Enemy.Name}] {intent.Describe(Enemy.Strength)}");

            if (intent.Damage > 0)
            {
                if (NegateNextAttack)
                {
                    NegateNextAttack = false;
                    AddLog("  룰 개변: 공격 무력화!");
                }
                else
                {
                    int dmg = PreviewEnemyDamage();
                    int absorbed = Math.Min(Block, dmg);
                    Block -= absorbed;
                    if (dmg - absorbed > 0) LoseHp(dmg - absorbed, "피격");
                    else AddLog($"  방어로 {absorbed} 전부 막음");
                    if (Thorns > 0)
                    {
                        AddLog("  반격!");
                        DealDamageToEnemy(Thorns);
                    }
                }
            }

            if (intent.Block > 0) Enemy.Block += intent.Block;
            if (intent.Strength > 0) Enemy.Strength += intent.Strength;
            for (int i = 0; i < intent.Burn && hand.Count > 0; i++)
            {
                int idx = rng.Next(hand.Count);
                AddLog($"  손패 소각: {hand[idx].Name}");
                hand.RemoveAt(idx);
            }

            Enemy.Advance();
        }

        void StartTurn()
        {
            Turn++;
            Ap = BaseAp;
            Block = 0;
            Thorns = 0;
            EnemyWeaken = 0f;
            HasSpun = false;
            lastResults.Clear();
            Phase = BattlePhase.Spin;
            AddLog($"── {Turn}턴 ──");
        }

        bool CheckEnd()
        {
            if (Player.Hp <= 0)
            {
                Phase = BattlePhase.Lost;
                AddLog("패배...");
                return true;
            }
            if (Enemy.Hp <= 0)
            {
                Phase = BattlePhase.Won;
                AddLog($"{Enemy.Name} 격파!");
                return true;
            }
            return false;
        }

        void AddLog(string line)
        {
            log.Add(line);
            if (log.Count > LogLimit) log.RemoveAt(0);
        }
    }
}
