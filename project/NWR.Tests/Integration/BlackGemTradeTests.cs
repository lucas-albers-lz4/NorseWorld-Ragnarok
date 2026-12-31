using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Integration
{
    [TestFixture]
    public class BlackGemTradeTests
    {
        const int Slot = SaveLoadScenarios.TestSlot;

        private static void ReachHalls(bool strengthDetour)
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            // ForestRoute uses seed 69. Seed 58 selects the bat hunt and
            // confused Traveling destination. Keep both the travel and loot real.
            using var stream = new SeededEngine(58);
            int reward = TravelTests.ForestRoute("Viking", Slot);
            using (var game = TravelTests.Load(reward)) {
                var hero = game.Player;
                ReachAsgard(game);
                Act(game, CreatureAction.caMove, Directions.DtZenith);
                Assert.AreEqual(GlobalVars.Layer_GodsFortress, hero.LayerID);
                var first = CollectAt(hero, "Scroll_Enchantment", 33, 14);
                var blessing = CollectAt(hero, "Scroll_Blessing", 35, 14);
                var travel = CollectAt(hero, "Scroll_Traveling", 35, 14);
                var second = CollectAt(hero, "Scroll_Enchantment", 36, 14);
                var third = CollectAt(hero, "Scroll_Enchantment", 37, 14);
                var transport = CollectAt(hero, "Scroll_Transport", 38, 14);
                if (strengthDetour) DrinkFortressPotions(game);
                Act(game, CreatureAction.caItemUse, transport.UID);
                Assert.AreEqual(GlobalVars.Field_Bazaar, hero.CurrentField.EntryID);
                WalkTo(hero, 54, 13, 100);
                BuyGem(game, first, second, third);

                game.DoPlayerAction(CreatureAction.caItemUse, blessing.UID);
                ((TestHost)GlobalVars.nwrHost).AnswerItemTarget(travel);
                game.ProcessGameStep();
                Assert.AreEqual(ItemState.is_Blessed, travel.State);
                Act(game, CreatureAction.caItemUse, travel.UID);
                FieldPlay.CrossToHalls(game);
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void Viking_SellsFortressScrollsAndUsesPaidGemAgainstGrynrWightAfterReload()
        {
            ReachHalls(strengthDetour: false);
            using (new SeededEngine(59))
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                Assert.AreEqual(2650, hero.Money);
                var gem = hero.FindItem("BlackGem");
                Assert.AreSame(hero, gem.Owner);
                Act(game, CreatureAction.caItemRemove, hero.PrimaryWeapon.UID);
                Act(game, CreatureAction.caItemWear, gem.UID);
                Assert.AreSame(gem, hero.PrimaryWeapon);
                Act(game, CreatureAction.caMove, Directions.DtNorth);
                var enemy = (NWCreature)hero.CurrentField.FindCreature(29, 9);
                Assert.IsNotNull(enemy);
                Assert.AreEqual("Wight", enemy.Entry.Sign);
                Assert.AreEqual(65, enemy.HPCur);
                var host = (TestHost)GlobalVars.nwrHost;
                int max = hero.HPMax;
                for (int shot = 0; shot < 3 && enemy.State != CreatureState.Dead; shot++) {
                    int turn = hero.Turn;
                    int hp = enemy.HPCur;
                    game.DoPlayerAction(CreatureAction.caItemUse, gem.UID);
                    Assert.AreSame(gem, host.PendingTarget.Source);
                    host.AnswerDirection(Directions.DtNorthEast);
                    if (enemy.State != CreatureState.Dead)
                        Assert.That(hp - enemy.HPCur, Is.InRange(25, 40));
                    Assert.AreEqual(max, hero.HPMax);
                    Assert.AreEqual(max, hero.HPCur);
                    game.ProcessGameStep();
                    FieldPlay.RequireSurvival(hero, turn);
                    Assert.AreEqual(turn + 1, hero.Turn);
                }
                Assert.AreEqual(CreatureState.Dead, enemy.State);
                Assert.AreSame(gem, hero.PrimaryWeapon);
                Assert.AreEqual(1, gem.Count);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        // The starter's Strength 18 leaves no physical hit chance against
        // the dragon's AC 20. Take ordinary doses without spending blessings.
        private static void DrinkFortressPotions(NWGameSpace game)
        {
            using var stream = new SeededEngine(59);
            var hero = game.Player;
            Assert.AreEqual(18, hero.Strength);
            WalkTo(hero, 37, 5);
            WalkTo(hero, 47, 5);
            for (int i = 0; i < 6; i++) {
                var potion = (Item)hero.CurrentField.Items.FindByCLSID(game.FindDataEntry("Potion_Strength").GUID);
                Assert.AreEqual(ItemState.is_Normal, potion.State);
                WalkTo(hero, potion.PosX, potion.PosY);
                Collect(hero, potion);
                Act(game, CreatureAction.caItemUse, potion.UID);
            }
            Assert.AreEqual(24, hero.Strength);
            WalkTo(hero, 47, 5);
            WalkTo(hero, 37, 5);
            WalkTo(hero, 38, 14);
        }

        [Test]
        public void PaidGem_FireDragonKillRewardsAndRecoveryVersusMissAndBreakage()
        {
            ReachHalls(strengthDetour: true);
            // Replay the same arrival, varying only the throw roll.
            foreach (bool hit in new[] { false, true }) {
                using var seed = new SeededEngine(59);
                using var game = TravelTests.Load();
                var hero = game.Player;
                var field = hero.CurrentField;
                var gem = hero.FindItem("BlackGem");
                var ring = hero.FindItem("Ring_SoulTrapping");
                int soul = ring.Bonus;
                Act(game, CreatureAction.caItemRemove, hero.PrimaryWeapon.UID);
                Act(game, CreatureAction.caItemWear, gem.UID);
                Act(game, CreatureAction.caMove, Directions.DtNorth);
                Assert.IsTrue(ring.InUse);
                Act(game, CreatureAction.caItemRemove, ring.UID);
                Assert.IsFalse(ring.InUse);
                Assert.AreSame(gem, hero.PrimaryWeapon);
                var dragon = (NWCreature)field.FindCreature(42, 10);
                Assert.IsNotNull(dragon);
                Assert.AreEqual("FireDragon", dragon.Entry.Sign);
                Assert.AreEqual(66, dragon.HPCur);
                Assert.AreEqual(107, hero.Experience);
                Assert.AreEqual(21, hero.HPCur);
                Assert.AreEqual(50, hero.HPMax);
                int turn = hero.Turn;
                using (new SeededEngine(hit ? 1 : 2))
                    game.DoPlayerAction(CreatureAction.caAttackShoot, Directions.DtNorthEast);
                Assert.AreEqual(hit ? CreatureState.Dead : CreatureState.Alive, dragon.State);
                Assert.AreEqual(hit ? 162 : 107, hero.Experience);
                Assert.AreEqual(hit ? 22 : 21, hero.HPCur);
                Assert.AreEqual(hit ? 51 : 50, hero.HPMax);
                Assert.AreEqual(soul, ring.Bonus);
                Assert.IsNull(hero.FindItem("BlackGem"));
                Assert.AreEqual(hit, field.Items.IndexOf(gem) >= 0);
                game.ProcessGameStep();
                FieldPlay.RequireSurvival(hero, turn);
                Assert.AreEqual(turn + 1, hero.Turn);
                if (hit) {
                    WalkTo(hero, 42, 10);
                    Collect(hero, gem);
                    Assert.AreEqual(1, CountItems(hero, "BlackGem"));
                } else {
                    Assert.AreEqual(66, dragon.HPCur);
                    Assert.AreEqual(-1, field.Items.IndexOf(gem));
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        private static void BuyGem(NWGameSpace game, params Item[] payment)
        {
            var hero = game.Player;
            var field = hero.CurrentField;
            var merchant = (NWCreature)field.FindBuilding(hero.PosX, hero.PosY).Holder;
            var gem = (Item)field.Items.FindByCLSID(game.FindDataEntry("BlackGem").GUID);
            Assert.IsNotNull(gem);
            Assert.AreEqual(hero.Location, gem.Location);
            gem.Identified = true; // As when opening the shop inventory.
            Assert.AreEqual(1, gem.Count);
            Assert.AreEqual(9600, gem.GetTradePrice(hero, merchant));
            Assert.AreEqual(1000, hero.Money);
            int till = merchant.Money;
            foreach (var scroll in payment) {
                Assert.IsFalse(hero.CanBuy(gem, merchant));
                Assert.IsTrue(merchant.CanBuy(scroll, hero));
                Assert.AreEqual(3750, scroll.GetTradePrice(merchant, hero));
                merchant.Buy(scroll, hero, true);
            }
            Assert.AreEqual(12250, hero.Money);
            Assert.IsTrue(hero.CanTake(gem, true));
            Assert.IsTrue(hero.CanBuy(gem, merchant));
            hero.Buy(gem, merchant, true);
            Assert.AreEqual(9600, hero.GetDebt(merchant.Name));
            hero.PayDebt(merchant);
            Assert.AreEqual(0, hero.GetDebt(merchant.Name));
            Assert.AreEqual(2650, hero.Money);
            Assert.AreEqual(till - 1650, merchant.Money);
            Assert.AreSame(hero, gem.Owner);
            Assert.AreEqual(-1, field.Items.IndexOf(gem));
        }
    }
}
