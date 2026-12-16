using System.Collections.Generic;
using NUnit.Framework;
using SlotRogue.Core;

namespace SlotRogue.Tests
{
    /// <summary>미리 정한 값을 순서대로 돌려주는 난수. 값이 떨어지면 0.</summary>
    sealed class ScriptedRandom : IRandom
    {
        readonly Queue<int> ints = new Queue<int>();
        readonly Queue<double> doubles = new Queue<double>();

        public ScriptedRandom Ints(params int[] values) { foreach (var v in values) ints.Enqueue(v); return this; }
        public ScriptedRandom Doubles(params double[] values) { foreach (var v in values) doubles.Enqueue(v); return this; }

        public int Next(int maxExclusive) => ints.Count > 0 ? ints.Dequeue() % maxExclusive : 0;
        public double NextDouble() => doubles.Count > 0 ? doubles.Dequeue() : 0.0;
    }

    public class PaylineTests
    {
        static SlotMachine Grid(SymbolType[] r0, SymbolType[] r1, SymbolType[] r2)
        {
            var s = new SlotMachine();
            s.SetRow(0, r0[0], r0[1], r0[2]);
            s.SetRow(1, r1[0], r1[1], r1[2]);
            s.SetRow(2, r2[0], r2[1], r2[2]);
            return s;
        }

        const SymbolType R = SymbolType.Revolver, S = SymbolType.SteelChip, G = SymbolType.GoldenChip,
            K = SymbolType.BloodKnife, J = SymbolType.Joker;

        [Test]
        public void ThreeMatch_TwoMatchSplit_AndMiss()
        {
            var results = PaylineEvaluator.Evaluate(Grid(
                new[] { R, R, R },   // 3매치
                new[] { S, G, S },   // 양 끝 2매치
                new[] { K, J, G })); // 꽝

            Assert.AreEqual(2, results.Count);
            Assert.AreEqual(0, results[0].LineIndex);
            Assert.AreEqual(R, results[0].Symbol);
            Assert.AreEqual(3, results[0].Count);
            Assert.AreEqual(1, results[1].LineIndex);
            Assert.AreEqual(S, results[1].Symbol);
            Assert.AreEqual(2, results[1].Count);
        }

        [Test]
        public void TwoMatch_OnRightPair()
        {
            var results = PaylineEvaluator.Evaluate(Grid(
                new[] { K, G, G }, new[] { K, J, S }, new[] { R, S, G }));
            Assert.AreEqual(1, results.Count);
            Assert.AreEqual(G, results[0].Symbol);
        }
    }

    public class BattleTests
    {
        const SymbolType R = SymbolType.Revolver, S = SymbolType.SteelChip, G = SymbolType.GoldenChip,
            K = SymbolType.BloodKnife, J = SymbolType.Joker;

        static PlayerState Player(int chips = 0)
        {
            var p = PlayerState.CreateDefault();
            p.Chips = chips;
            return p;
        }

        static Battle NewBattle(IRandom rng = null, PlayerState player = null, Enemy enemy = null) =>
            new Battle(player ?? Player(), enemy ?? new Enemy("허수아비", 100, new Intent(damage: 10)), rng ?? new ScriptedRandom());

        /// <summary>스핀 후 그리드를 원하는 값으로 덮어쓰고 정산한다.</summary>
        static void SpinAndCollect(Battle b, SymbolType[] r0, SymbolType[] r1, SymbolType[] r2)
        {
            Assert.IsTrue(b.Spin());
            b.Slot.SetRow(0, r0[0], r0[1], r0[2]);
            b.Slot.SetRow(1, r1[0], r1[1], r1[2]);
            b.Slot.SetRow(2, r2[0], r2[1], r2[2]);
            Assert.IsTrue(b.Collect());
        }

        static readonly SymbolType[] Miss1 = { K, J, G };
        static readonly SymbolType[] Miss2 = { G, K, J };

        [Test]
        public void Collect_GivesBaseAndUpgradedCards_AndMultiLineChips()
        {
            var b = NewBattle();
            SpinAndCollect(b, new[] { R, R, R }, new[] { S, S, G }, Miss1);

            Assert.AreEqual(BattlePhase.Action, b.Phase);
            Assert.AreEqual(2, b.Hand.Count);
            Assert.AreEqual("연발 사격+", b.Hand[0].Name);
            Assert.AreEqual("칩 방벽", b.Hand[1].Name);
            Assert.AreEqual(2, b.Player.Chips, "2라인 적중 → 칩 +2");
            Assert.AreEqual(2, b.JackpotGauge, "3매치 1 + 추가 라인 1");
        }

        [Test]
        public void Collect_OnlyOncePerTurn()
        {
            var b = NewBattle();
            SpinAndCollect(b, new[] { R, R, G }, Miss1, Miss2);
            Assert.IsFalse(b.Collect());
            Assert.IsFalse(b.Spin());
            Assert.AreEqual(1, b.Hand.Count);
        }

        [Test]
        public void Reroll_UsesTokenFirst_ThenChips_AndRespinsWholeGrid()
        {
            var b = NewBattle(player: Player(chips: 2));
            b.Player.RerollTokens = 1;
            Assert.IsFalse(b.Reroll(), "스핀 전에는 리롤 불가");
            b.Spin();
            b.Slot.SetRow(0, J, K, G);

            Assert.IsTrue(b.Reroll());
            Assert.AreEqual(0, b.Player.RerollTokens);
            Assert.AreEqual(2, b.Player.Chips);
            // ScriptedRandom 기본값 0 → 풀의 첫 심볼(리볼버)로 전부 다시 채워짐
            for (int reel = 0; reel < SlotMachine.Reels; reel++)
                Assert.AreEqual(R, b.Slot.Get(0, reel), "모든 릴이 다시 굴러감");

            Assert.IsTrue(b.Reroll());
            Assert.AreEqual(0, b.Player.Chips);
            Assert.IsFalse(b.Reroll(), "자원 부족");
        }

        [Test]
        public void HandOverflow_ConvertsToChips()
        {
            var b = NewBattle();
            // 3턴 동안 매 턴 3장씩 받되 카드를 쓰지 않으면 8장 + 1장 환전
            for (int turn = 0; turn < 3; turn++)
            {
                int chipsBefore = b.Player.Chips;
                SpinAndCollect(b, new[] { R, R, G }, new[] { S, S, K }, new[] { G, G, J });
                if (turn < 2) Assert.AreEqual(chipsBefore + 3, b.Player.Chips);
                b.EndTurn();
            }
            Assert.AreEqual(Battle.HandLimit, b.Hand.Count);
        }

        [Test]
        public void PreviewCollect_MatchesActualCollect_IncludingOverflowAndJackpot()
        {
            var b = NewBattle();
            // 매 턴 3라인 2매치(게이지 +2, 칩 +3, 3장): 2턴째 잭팟, 3턴째 손패 8장 초과 1장
            for (int turn = 0; turn < 3; turn++)
            {
                Assert.IsTrue(b.Spin());
                b.Slot.SetRow(0, R, R, G);
                b.Slot.SetRow(1, S, S, K);
                b.Slot.SetRow(2, G, G, J);

                int handBefore = b.Hand.Count, chipsBefore = b.Player.Chips, gaugeBefore = b.JackpotGauge;
                var p = b.PreviewCollect();
                Assert.AreEqual(handBefore, b.Hand.Count, "미리보기는 상태를 바꾸지 않음");
                Assert.AreEqual(BattlePhase.Spin, b.Phase);

                Assert.IsTrue(b.Collect());
                Assert.AreEqual(3, p.Lines.Count);
                for (int i = 0; i < p.CardsThatFit; i++)
                    Assert.AreEqual(p.Cards[i].Symbol, b.Hand[handBefore + i].Symbol); // 잭팟이면 강화되므로 이름 대신 심볼 비교
                Assert.AreEqual(handBefore + p.CardsThatFit, b.Hand.Count);
                Assert.AreEqual(chipsBefore + p.BonusChips + p.OverflowCount, b.Player.Chips);
                Assert.AreEqual(turn == 1, p.Jackpot);
                Assert.AreEqual((gaugeBefore + p.GaugeGain) % Battle.JackpotMax, b.JackpotGauge);
                Assert.AreEqual(turn == 2 ? 1 : 0, p.OverflowCount);
                b.EndTurn();
            }
        }

        [Test]
        public void PreviewCollect_Miss()
        {
            var b = NewBattle();
            b.Spin();
            b.Slot.SetRow(0, J, K, G);
            b.Slot.SetRow(1, K, J, G);
            b.Slot.SetRow(2, G, K, J);
            var p = b.PreviewCollect();
            Assert.IsTrue(p.IsMiss);
            Assert.AreEqual(0, p.Cards.Count);
            Assert.AreEqual(0, p.BonusChips);
            Assert.IsFalse(p.Jackpot);
        }

        [Test]
        public void Jackpot_UpgradesAllBaseCardsInHand()
        {
            var b = NewBattle();
            // 3라인 모두 2매치: 게이지 +2, 3장 획득
            SpinAndCollect(b, new[] { R, R, G }, new[] { S, S, K }, new[] { K, K, J });
            Assert.AreEqual(2, b.JackpotGauge);
            b.EndTurn();
            // 다시 3라인: 게이지 4 → 잭팟
            SpinAndCollect(b, new[] { R, R, G }, new[] { S, S, K }, new[] { K, K, J });

            Assert.AreEqual(0, b.JackpotGauge);
            foreach (var c in b.Hand) Assert.IsTrue(c.Upgraded, c.Name);
        }

        [Test]
        public void Joker_CopiesTarget_ButNotAnotherJoker()
        {
            var b = NewBattle();
            SpinAndCollect(b, new[] { J, J, G }, new[] { R, R, K }, new[] { J, K, J });
            // 손패: 패 복제, 단발 사격, 패 복제
            Assert.IsFalse(b.PlayCard(0, 2), "조커 → 조커 복제 불가");
            Assert.IsFalse(b.PlayCard(0, 0), "자기 자신 불가");
            Assert.IsTrue(b.PlayCard(0, 1));

            Assert.AreEqual(2, b.Ap);
            Assert.AreEqual(3, b.Hand.Count);
            Assert.AreEqual(2, CountByName(b, "단발 사격"));
        }

        [Test]
        public void Multiplier_AppliesToNextAttackOnce()
        {
            var b = NewBattle();
            SpinAndCollect(b, new[] { SymbolType.DoubleDown, SymbolType.DoubleDown, G }, new[] { R, R, K }, new[] { R, K, R });
            // 손패: 배수 선언, 단발 사격, 단발 사격
            b.PlayCard(0);
            b.PlayCard(0);
            Assert.AreEqual(100 - 9, b.Enemy.Hp, "6 × 1.5 = 9");
            b.PlayCard(0);
            Assert.AreEqual(100 - 9 - 6, b.Enemy.Hp, "배율은 한 번만");
        }

        [Test]
        public void Gamble_SuccessAndFailure()
        {
            var rng = new ScriptedRandom().Doubles(0.2, 0.9);
            var b = NewBattle(rng);
            var rr = SymbolType.RussianRoulette;
            SpinAndCollect(b, new[] { rr, rr, G }, new[] { rr, K, rr }, Miss1);

            b.PlayCard(0);
            Assert.AreEqual(100 - 22, b.Enemy.Hp);
            b.PlayCard(0);
            Assert.AreEqual(100 - 22, b.Enemy.Hp);
            Assert.AreEqual(60 - 6, b.Player.Hp);
        }

        [Test]
        public void EnemyAttack_BlockedThenThorns()
        {
            var b = NewBattle();
            SpinAndCollect(b, new[] { S, S, S }, Miss1, Miss2);
            b.PlayCard(0); // 중장 칩+: 방어 13, 반격 3
            b.EndTurn();   // 적 공격 10

            Assert.AreEqual(60, b.Player.Hp);
            Assert.AreEqual(97, b.Enemy.Hp);
            Assert.AreEqual(BattlePhase.Spin, b.Phase);
            Assert.AreEqual(2, b.Turn);
            Assert.AreEqual(0, b.Block, "방어는 턴 시작 시 초기화");
        }

        [Test]
        public void DealerEye_WeakenAndNegate()
        {
            var de = SymbolType.DealerEye;
            var b = NewBattle();
            SpinAndCollect(b, new[] { de, de, G }, Miss1, Miss2);
            b.PlayCard(0); // 패 읽기: 약화 30% + 드로우
            Assert.AreEqual(7, b.PreviewEnemyDamage());
            b.EndTurn();
            Assert.AreEqual(53, b.Player.Hp);

            SpinAndCollect(b, new[] { de, de, de }, Miss1, Miss2);
            b.PlayCard(b.Hand.Count - 1); // 룰 개변+
            b.EndTurn();
            Assert.AreEqual(53, b.Player.Hp, "공격 무력화");
            Assert.IsFalse(b.NegateNextAttack);
        }

        [Test]
        public void EnemyBurnsCards_AndStrengthStacks()
        {
            var enemy = new Enemy("소각꾼", 100, new Intent(strength: 2, burn: 2), new Intent(damage: 5));
            var b = NewBattle(enemy: enemy);
            SpinAndCollect(b, new[] { R, R, G }, new[] { S, S, K }, new[] { K, K, J });
            b.EndTurn();

            Assert.AreEqual(1, b.Hand.Count);
            Assert.AreEqual(2, b.Enemy.Strength);
            Assert.AreEqual(7, b.PreviewEnemyDamage());
        }

        [Test]
        public void SelfDamage_CanKillPlayer()
        {
            var p = Player();
            p.Hp = 2;
            var b = NewBattle(player: p);
            SpinAndCollect(b, new[] { K, K, G }, Miss1, Miss2);
            b.PlayCard(0);
            Assert.AreEqual(BattlePhase.Lost, b.Phase);
        }

        [Test]
        public void Events_CollectOrder_AndEnemyAttack()
        {
            var b = NewBattle();
            var events = new List<BattleEvent>();
            b.EventRaised += events.Add;

            SpinAndCollect(b, new[] { R, R, R }, new[] { S, S, G }, Miss1);
            CollectionAssert.AreEqual(new[]
            {
                BattleEventType.Spun,
                BattleEventType.Collected,
                BattleEventType.CardGained,
                BattleEventType.CardGained,
                BattleEventType.ChipsChanged,
                BattleEventType.JackpotGaugeChanged,
            }, events.ConvertAll(e => e.Type));
            Assert.AreEqual(2, events[1].Amount);
            Assert.AreEqual("연발 사격+", events[2].Card.Name);
            Assert.AreEqual(0, events[2].Index);

            events.Clear();
            b.PlayCard(1); // 칩 방벽: 방어 7
            b.EndTurn();   // 적 공격 10 → 방어 7 흡수, HP -3
            var hit = events.Find(e => e.Type == BattleEventType.PlayerDamaged);
            Assert.AreEqual(3, hit.Amount);
            Assert.AreEqual(7, hit.Absorbed);
            Assert.AreEqual(57, hit.Value);
            Assert.IsFalse(hit.IsSelf);
            Assert.AreEqual(BattleEventType.TurnStarted, events[events.Count - 1].Type);
        }

        [Test]
        public void Events_WinIsRaisedOnce()
        {
            var b = NewBattle(enemy: new Enemy("약골", 5, new Intent(damage: 1)));
            int wins = 0;
            b.EventRaised += e => { if (e.Type == BattleEventType.BattleWon) wins++; };
            SpinAndCollect(b, new[] { R, R, G }, Miss1, Miss2);
            b.PlayCard(0);
            Assert.AreEqual(BattlePhase.Won, b.Phase);
            Assert.AreEqual(1, wins);
            Assert.IsFalse(b.EndTurn());
        }

        static int CountByName(Battle b, string name)
        {
            int n = 0;
            foreach (var c in b.Hand) if (c.Name == name) n++;
            return n;
        }
    }

    public class RunTests
    {
        [Test]
        public void WinningBattle_GoesToShop_WithChips_ThenNextFloor()
        {
            var run = new Run(new ScriptedRandom());
            int chips = run.Player.Chips;
            ForceWin(run);
            int afterBattle = run.Player.Chips;
            run.Refresh();
            Assert.AreEqual(RunPhase.Shop, run.Phase);
            Assert.AreEqual(afterBattle + Run.WinChips(0), run.Player.Chips);
            Assert.AreEqual(Shop.RelicSlots + Shop.AddSlots + 2, run.Shop.Items.Count);

            run.LeaveShop();
            Assert.AreEqual(1, run.Floor);
            Assert.AreEqual(RunPhase.Battle, run.Phase);
            Assert.IsNull(run.Shop);
        }

        [Test]
        public void LastFloorWin_IsVictory()
        {
            var run = new Run(new ScriptedRandom());
            for (int i = 0; i < EnemyRoster.Count - 1; i++)
            {
                ForceWin(run);
                run.Refresh();
                run.LeaveShop();
            }
            ForceWin(run);
            run.Refresh();
            Assert.AreEqual(RunPhase.Victory, run.Phase);
        }

        internal static Run RunInShop()
        {
            var run = new Run(new ScriptedRandom());
            ForceWin(run);
            run.Refresh();
            Assert.AreEqual(RunPhase.Shop, run.Phase);
            return run;
        }

        /// <summary>러시안 룰렛 3매치 카드를 반복 사용해 적을 쓰러뜨린다 (ScriptedRandom 기본값 0.0 → 항상 성공).</summary>
        internal static void ForceWin(Run run)
        {
            var b = run.Battle;
            var rr = SymbolType.RussianRoulette;
            while (!b.IsOver)
            {
                Assert.IsTrue(b.Spin());
                b.Slot.SetRow(0, rr, rr, rr);
                b.Slot.SetRow(1, rr, rr, rr);
                b.Slot.SetRow(2, rr, rr, rr);
                b.Collect();
                while (b.CanPlay(0) && !b.IsOver) b.PlayCard(0);
                if (!b.IsOver) b.EndTurn();
            }
            Assert.AreEqual(BattlePhase.Won, b.Phase);
        }
    }
}
