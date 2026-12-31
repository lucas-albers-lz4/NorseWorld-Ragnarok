using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration.Scenarios;
using NWR.Universe;

namespace NWR.Tests.Integration
{
    [TestFixture]
    public class MovingFumeTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

        [Test]
        public void SameConjurer_ComparesIceWithPaidRestockAgainstMovingFume()
        {
            string checkpoint;
            using (new SeededEngine(69)) {
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using var game = TravelTests.Load();
                // Select a real starting Ice wand. Buy the bow and both stacks at village prices.
                using (new SeededEngine(2)) game.SelectHero("Conjurer", "Scout");
                var hero = game.Player;
                Assert.AreEqual(12, hero.FindItem("Wand_Ice").Bonus);
                Assert.IsNull(hero.FindItem("Arrow"));
                var arrows = VillageShop.FindSupply(game, "Arrow", 400);
                VillageShop.Pay(hero, arrows);
                VillageShop.Equip(game, arrows, true);
                VillageShop.Pay(hero, VillageShop.FindSupply(game, "LongBow", 300));

                // Isolate the encounter before saving. Neither actor is frozen.
                var elder = game.FindCreature(GlobalVars.cid_Oldman);
                var field = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
                field.Creatures.Clear();
                field.Items.Clear();
                field.FillBackground(PlaceID.pid_Grass);
                field.FillForeground(PlaceID.pid_Undefined);
                elder.TransferTo(GlobalVars.Layer_Midgard, 4, 4, 21, 10, StaticData.MapArea, true, false);
                field.AddCreature(12, 10, game.FindDataEntry("WeirdFume").GUID);
                checkpoint = PlayerSnapshot.Describe(hero);
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            Replay(checkpoint, restock: false);
            Replay(checkpoint, restock: true);
        }

        private static void Replay(string checkpoint, bool restock)
        {
            using var seed = new SeededEngine(1);
            using var game = TravelTests.Load();
            var hero = game.Player;
            Assert.AreEqual(checkpoint, PlayerSnapshot.Describe(hero));
            int start = hero.Turn;
            Assert.AreEqual(165, start);
            var arrows = hero.FindItem("Arrow");
            Assert.IsTrue(arrows.InUse);
            Assert.AreEqual(16, arrows.Count);
            if (restock) VillageShop.Pay(hero, VillageShop.FindSupply(game, "Arrow", 400), arrows);
            int departure = hero.Turn;
            Assert.AreEqual(restock ? 67 : 0, departure - start);
            Assert.AreEqual(restock ? 503 : 666, hero.Money);
            Assert.AreEqual(0, hero.GetDebt(ShopTests.Merchant(hero).Name));
            Assert.AreEqual(restock ? 33 : 16, arrows.Count);

            var elder = game.FindCreature(GlobalVars.cid_Oldman);
            var fume = (NWCreature)elder.CurrentField.Creatures.FindByCLSID(game.FindDataEntry("WeirdFume").GUID);
            var ice = hero.FindItem("Wand_Ice");
            Assert.AreEqual(16, fume.HPCur);
            Assert.IsFalse(elder.FieldCleared);
            int elderHP = elder.HPCur;
            // Skip overland travel and reset combat rolls so both approaches
            // have the same opening shots despite different restock waits.
            hero.TransferTo(GlobalVars.Layer_Midgard, 4, 4, 20, 10, StaticData.MapArea, true, false);
            var previous = FieldPlay.AfterAction;
            int ammo = arrows.Count, hpAfterVolley = -1;
            var origin = fume.Location.Clone();
            bool moved = false;
            try {
                FieldPlay.AfterAction = player => {
                    if (fume.State == CreatureState.Alive && !origin.Equals(fume.Location)) moved = true;
                    if (hpAfterVolley < 0 && ammo - (player.FindItem("Arrow")?.Count ?? 0) == 16) {
                        hpAfterVolley = fume.HPCur;
                        Assert.AreEqual(12, ice.Bonus);
                    }
                };
                using (new SeededEngine(69))
                    FieldPlay.ClearAndReturn(game, elder, 100, avoidTraps: true, requireXP: false, fightFume: true);
            } finally {
                FieldPlay.AfterAction = previous;
            }
            Assert.IsTrue(moved);
            Assert.AreEqual(9, hpAfterVolley);
            Assert.AreEqual(CreatureState.Dead, fume.State);
            Assert.AreSame(hero, fume.LastAttacker);
            Assert.AreEqual(restock ? 47 : 37, hero.Turn - departure);
            Assert.AreEqual(20, hero.HPCur);
            Assert.AreEqual(restock ? 4 : 0, hero.Experience);
            int remaining = hero.FindItem("Arrow")?.Count ?? 0;
            Assert.AreEqual(restock ? 1 : 0, remaining);
            Assert.AreEqual(restock ? 12 : 9, ice.Bonus);
            Assert.AreEqual(elderHP, elder.HPCur);
            Assert.IsTrue(hero.IsNear(elder.Location));
            Assert.IsTrue(elder.FieldCleared);
            Console.WriteLine("{0}: {1} extra shopping turns, return {2}, HP {3}, XP {4}, arrows {5}/{6}, Ice {7}, coins {8}",
                restock ? "Restock" : "Ice", departure - start, hero.Turn, hero.HPCur, hero.Experience,
                remaining, ammo, ice.Bonus, hero.Money);

            var reward = DialogScenarios.OldmanReward(Root);
            DialogScenarios.RequireSwords(elder, hero, 1, 0);
            Assert.IsTrue(DialogScript.Check(elder, hero, DialogScenarios.RequiredText(reward.ParentNode, "Condition")));
            Assert.IsTrue(DialogScript.Check(elder, hero, DialogScenarios.RequiredText(reward, "Condition")));
            Assert.IsTrue(DialogScript.Check(elder, hero, DialogScenarios.RequiredText(reward, "Action")));
            DialogScenarios.RequireSwords(elder, hero, 0, 1);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
