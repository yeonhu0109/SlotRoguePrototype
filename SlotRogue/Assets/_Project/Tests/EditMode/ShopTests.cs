using NUnit.Framework;
using SlotRogue.Core;

namespace SlotRogue.Tests
{
    public class ShopTests
    {
        const SymbolType R = SymbolType.Revolver, S = SymbolType.SteelChip, G = SymbolType.GoldenChip,
            K = SymbolType.BloodKnife, J = SymbolType.Joker;
        static readonly SymbolType[] Miss1 = { K, J, G };
        static readonly SymbolType[] Miss2 = { G, K, J };

        static int IndexOf(Run run, ShopItemKind kind)
        {
            for (int i = 0; i < run.Shop.Items.Count; i++)
                if (run.Shop.Items[i].Kind == kind) return i;
            Assert.Fail($"{kind} 진열 없음");
            return -1;
        }

        [Test]
        public void Buy_RequiresChips_AndCanOnlyBuyOnce()
        {
            var run = RunTests.RunInShop();
            int relic = IndexOf(run, ShopItemKind.Relic);
            var item = run.Shop.Items[relic];

            run.Player.Chips = item.Price - 1;
            Assert.IsFalse(run.Buy(relic));

            run.Player.Chips = item.Price + 5;
            Assert.IsTrue(run.Buy(relic));
            Assert.AreEqual(5, run.Player.Chips);
            Assert.IsTrue(run.Player.HasRelic(item.Relic));
            Assert.IsTrue(item.Sold);
            Assert.IsFalse(run.Buy(relic));
        }

        [Test]
        public void Buy_AddUpgradeRemove_ChangePool()
        {
            var run = RunTests.RunInShop();
            run.Player.Chips = 100;

            int add = IndexOf(run, ShopItemKind.AddSymbol);
            var addSym = run.Shop.Items[add].Symbol;
            int before = run.Player.CountOf(addSym);
            Assert.IsTrue(run.Buy(add));
            Assert.AreEqual(before + Run.CopiesPerReward, run.Player.CountOf(addSym));

            int up = IndexOf(run, ShopItemKind.UpgradeSymbol);
            Assert.IsTrue(run.Buy(up));
            Assert.IsTrue(run.Player.UpgradedSymbols.Contains(run.Shop.Items[up].Symbol));

            int rm = IndexOf(run, ShopItemKind.RemoveSymbol);
            var rmSym = run.Shop.Items[rm].Symbol;
            int count = run.Player.CountOf(rmSym);
            Assert.IsTrue(run.Buy(rm));
            Assert.AreEqual(count - 1, run.Player.CountOf(rmSym));
        }

        [Test]
        public void Shop_DoesNotOfferOwnedRelics()
        {
            var run = new Run(new ScriptedRandom());
            run.Player.Relics.Add(RelicType.LuckyCoin);
            run.Player.Relics.Add(RelicType.AmmoBelt);
            run.Player.Relics.Add(RelicType.SteelVest);
            RunTests.ForceWin(run);
            run.Refresh();
            foreach (var item in run.Shop.Items)
                if (item.Kind == ShopItemKind.Relic)
                    Assert.IsFalse(run.Player.HasRelic(item.Relic));
        }

        // ───────────── 유물 효과 / 심볼 강화 ─────────────

        static Battle NewBattle(PlayerState p) =>
            new Battle(p, new Enemy("허수아비", 100, new Intent(damage: 10)), new ScriptedRandom());

        static PlayerState Player(params RelicType[] relics)
        {
            var p = PlayerState.CreateDefault();
            p.Chips = 0;
            p.Relics.AddRange(relics);
            return p;
        }

        static void SetGrid(Battle b, SymbolType[] r0, SymbolType[] r1, SymbolType[] r2)
        {
            Assert.IsTrue(b.Spin());
            b.Slot.SetRow(0, r0[0], r0[1], r0[2]);
            b.Slot.SetRow(1, r1[0], r1[1], r1[2]);
            b.Slot.SetRow(2, r2[0], r2[1], r2[2]);
        }

        [Test]
        public void UpgradedSymbol_TwoMatchGivesUpgradedCard()
        {
            var p = Player();
            p.UpgradedSymbols.Add(R);
            var b = NewBattle(p);
            SetGrid(b, new[] { R, R, G }, Miss1, Miss2);
            Assert.IsTrue(b.PreviewCollect().Cards[0].Upgraded);
            b.Collect();
            Assert.IsTrue(b.Hand[0].Upgraded);
        }

        [Test]
        public void LuckyCoin_And_JackpotLamp_BoostThreeMatch()
        {
            var plain = NewBattle(Player());
            SetGrid(plain, new[] { R, R, R }, Miss1, Miss2);
            var basePreview = plain.PreviewCollect();

            var b = NewBattle(Player(RelicType.LuckyCoin, RelicType.JackpotLamp));
            SetGrid(b, new[] { R, R, R }, Miss1, Miss2);
            var preview = b.PreviewCollect();
            Assert.AreEqual(basePreview.BonusChips + RelicDatabase.LuckyCoinChips, preview.BonusChips);
            Assert.AreEqual(basePreview.GaugeGain + 1, preview.GaugeGain);

            b.Collect();
            Assert.AreEqual(preview.BonusChips, b.Player.Chips);
            Assert.AreEqual(preview.GaugeGain, b.JackpotGauge);
        }

        [Test]
        public void AmmoBelt_AddsAttackDamage()
        {
            int Damage(PlayerState p)
            {
                var b = NewBattle(p);
                SetGrid(b, new[] { R, R, G }, Miss1, Miss2);
                b.Collect();
                int hp = b.Enemy.Hp;
                Assert.IsTrue(b.PlayCard(0));
                return hp - b.Enemy.Hp;
            }
            Assert.AreEqual(Damage(Player()) + RelicDatabase.AmmoBeltDamage, Damage(Player(RelicType.AmmoBelt)));
        }

        [Test]
        public void SteelVest_StartsWithBlock()
        {
            Assert.AreEqual(RelicDatabase.SteelVestBlock, NewBattle(Player(RelicType.SteelVest)).Block);
            Assert.AreEqual(0, NewBattle(Player()).Block);
        }

        [Test]
        public void RegularCustomer_FirstRerollEachTurnIsFree()
        {
            var b = NewBattle(Player(RelicType.RegularCustomer));
            Assert.IsTrue(b.Spin());
            Assert.IsTrue(b.CanReroll);
            Assert.IsTrue(b.Reroll());
            Assert.AreEqual(0, b.Player.Chips);
            Assert.IsFalse(b.CanReroll); // 칩 0, 토큰 0
        }

        [Test]
        public void BloodRing_HealsOnWin()
        {
            var run = new Run(new ScriptedRandom());
            run.Player.Relics.Add(RelicType.BloodRing);
            RunTests.ForceWin(run);
            int hp = run.Player.Hp;
            run.Refresh();
            Assert.AreEqual(System.Math.Min(run.Player.MaxHp, hp + RelicDatabase.BloodRingHeal), run.Player.Hp);
        }
    }
}
