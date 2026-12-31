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
            string checkpoint = Prepare();
            Replay(checkpoint, restock: false, walk: 0, pursuit: 37, volleyHP: 9, arrowsLeft: 0);
            Replay(checkpoint, restock: true, walk: 0, pursuit: 47, volleyHP: 9, arrowsLeft: 1);
        }

        [Test]
        public void WalkFromSmithy_EasternFumeExtraArrowsSpareIce()
        {
            string checkpoint = Prepare((69, 8));
            Replay(checkpoint, restock: false, walk: 84, pursuit: 87, volleyHP: 9, arrowsLeft: 0);
            Replay(checkpoint, restock: true, walk: 82, pursuit: 123, volleyHP: 10, arrowsLeft: 6);
        }

        [Test]
        public void WalkFromSmithy_WesternFumeStillNeedsIceAfterRestock()
        {
            string checkpoint = Prepare((14, 11));
            Replay(checkpoint, restock: false, walk: 84, pursuit: 57, volleyHP: 11, arrowsLeft: 0);
            Replay(checkpoint, restock: true, walk: 96, pursuit: 70, volleyHP: 8, arrowsLeft: 0);
        }

        // #141. The pursuit drives the first crossing. Direct just the next
        // two one-tile steps so the player can defer the claim at Oldman.
        [Test]
        public void EscapedFume_ReentryBlocksDemonBaneUntilFieldClearsAgain()
        {
            string checkpoint = Prepare((42, 2));
            using var seed = new SeededEngine(1);
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                Assert.AreEqual(checkpoint, PlayerSnapshot.Describe(hero));
                VillageShop.Pay(hero, VillageShop.FindSupply(game, "Arrow", 400), hero.FindItem("Arrow"));
                Assert.AreEqual(33, hero.FindItem("Arrow").Count);
                var elder = game.FindCreature(GlobalVars.cid_Oldman);
                var fume = (NWCreature)elder.CurrentField.Creatures.FindByCLSID(game.FindDataEntry("WeirdFume").GUID);
                using (new SeededEngine(69)) TravelTests.WalkForest(game, elder);
                Assert.AreEqual(314, hero.Turn);
                Assert.IsFalse(elder.FieldCleared);
                int escaped = -1;
                var previous = FieldPlay.AfterAction;
                try {
                    FieldPlay.AfterAction = player => {
                        if (escaped == -1 && fume.CurrentField != elder.CurrentField) escaped = player.Turn;
                    };
                    using (new SeededEngine(69))
                        FieldPlay.ClearAndReturn(game, elder, 150, avoidTraps: true, requireXP: false, fightFume: true);
                } finally {
                    FieldPlay.AfterAction = previous;
                }
                Assert.AreEqual(338, escaped);
                Console.WriteLine("Fume escaped north on turn {0}, returned to Oldman on turn {1}", escaped, hero.Turn);
                Assert.AreSame(fume, CheckEscape(game, outside: true));
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = TravelTests.Load()) {
                var fume = CheckEscape(game, outside: true);
                fume.MoveTo(fume.PosX, fume.PosY + 1);
                Assert.AreSame(fume, CheckEscape(game, outside: false));
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = TravelTests.Load()) {
                var fume = CheckEscape(game, outside: false);
                fume.MoveTo(fume.PosX, fume.PosY - 1);
                Assert.AreSame(fume, CheckEscape(game, outside: true));
                var reward = DialogScenarios.OldmanReward(Root);
                var elder = game.FindCreature(GlobalVars.cid_Oldman);
                Assert.IsTrue(DialogScript.Check(elder, game.Player, DialogScenarios.RequiredText(reward, "Action")));
                CheckEscape(game, outside: true, claimed: true);
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = TravelTests.Load()) {
                CheckEscape(game, outside: true, claimed: true);
                var elder = game.FindCreature(GlobalVars.cid_Oldman);
                string transfer = DialogScenarios.RequiredText(DialogScenarios.OldmanReward(Root), "Action");
                Assert.IsFalse(DialogScript.Check(elder, game.Player, transfer), "Stale reward action");
                DialogScenarios.RequireSwords(elder, game.Player, 0, 1);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        private static NWCreature CheckEscape(NWGameSpace game, bool outside, bool claimed = false)
        {
            var hero = game.Player;
            var elder = game.FindCreature(GlobalVars.cid_Oldman);
            var forest = game.GetField(GlobalVars.Layer_Midgard, 3, 4);
            var north = game.GetField(GlobalVars.Layer_Midgard, 3, 3);
            var fume = (NWCreature)(outside ? north.FindCreature(38, 17) : forest.FindCreature(38, 0));
            Assert.IsNotNull(fume);
            Assert.AreEqual("WeirdFume", fume.Entry.Sign);
            Assert.AreSame(outside ? north : forest, fume.CurrentField);
            // A Dwarf can occupy the vacated tile while the hero walks back.
            Assert.AreNotSame(fume, outside ? forest.FindCreature(38, 0) : north.FindCreature(38, 17));
            Assert.AreEqual(-1, (outside ? forest : north).Creatures.IndexOf(fume));
            Assert.GreaterOrEqual(fume.CurrentField.Creatures.IndexOf(fume), 0);
            Assert.AreEqual(CreatureState.Alive, fume.State);
            Assert.AreEqual(3, fume.HPCur);
            Assert.IsTrue(elder.IsEnemy(fume));
            Assert.AreSame(forest, hero.CurrentField);
            Assert.AreSame(forest, elder.CurrentField);
            Assert.IsTrue(hero.IsNear(elder.Location));
            Assert.AreEqual(343, hero.Turn);
            Assert.AreEqual(0, hero.Experience);
            Assert.AreEqual(21, hero.FindItem("Arrow").Count);
            Assert.AreEqual(12, hero.FindItem("Wand_Ice").Bonus);

            var reward = DialogScenarios.OldmanReward(Root);
            Assert.AreEqual(outside, elder.FieldCleared);
            Assert.AreEqual(outside, DialogScript.Check(elder, hero, DialogScenarios.RequiredText(reward, "Condition")));
            Assert.AreEqual(!claimed, DialogScript.Check(elder, hero, DialogScenarios.RequiredText(reward.ParentNode, "Condition")));
            DialogScenarios.RequireSwords(elder, hero, claimed ? 0 : 1, claimed ? 1 : 0);
            return fume;
        }

        private static string Prepare((int x, int y)? forestSite = null)
        {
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
                if (forestSite.HasValue) {
                    // Slot 8 has no Fume here. Replace Oldman's enemies with one
                    // on a former enemy tile. Keep his location, neutral actors,
                    // trees, traps, items and the route from the village intact.
                    var field = elder.CurrentField;
                    var site = forestSite.Value;
                    for (int i = field.Creatures.Count - 1; i >= 0; i--) {
                        var other = field.Creatures[i];
                        if (other != elder && elder.IsEnemy(other)) field.Creatures.Delete(i);
                    }
                    field.AddCreature(site.x, site.y, game.FindDataEntry("WeirdFume").GUID);
                } else {
                    var field = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
                    TestWorld.ClearCreatures(field);
                    field.Items.Clear();
                    field.FillBackground(PlaceID.pid_Grass);
                    field.FillForeground(PlaceID.pid_Undefined);
                    elder.TransferTo(GlobalVars.Layer_Midgard, 4, 4, 21, 10, StaticData.MapArea, true, false);
                    field.AddCreature(12, 10, game.FindDataEntry("WeirdFume").GUID);
                }
                string checkpoint = PlayerSnapshot.Describe(hero);
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                return checkpoint;
            }
        }

        private static void Replay(string checkpoint, bool restock, int walk, int pursuit, int volleyHP, int arrowsLeft)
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
            var reward = DialogScenarios.OldmanReward(Root);
            if (walk > 0) {
                Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
                Console.WriteLine("Leaving smithy on turn {0} for Fume at {1}", departure, fume.Location);
                using (new SeededEngine(69)) TravelTests.WalkForest(game, elder);
                Assert.AreEqual(walk, hero.Turn - departure, "Travel to Oldman");
                Assert.AreEqual(GlobalVars.Land_Forest, hero.CurrentField.LandID);
                Assert.AreSame(elder.CurrentField, hero.CurrentField);
                Assert.IsTrue(hero.IsNear(elder.Location));
                Assert.AreEqual(CreatureState.Alive, fume.State);
                Assert.AreEqual(16, fume.HPCur);
                Assert.IsFalse(DialogScript.Check(elder, hero, DialogScenarios.RequiredText(reward, "Condition")),
                    "DemonBane was available before the pursuit");
                Console.WriteLine("Met Oldman on turn {0} with {1} HP, Fume at {2}", hero.Turn, hero.HPCur, fume.Location);
            } else {
                hero.TransferTo(GlobalVars.Layer_Midgard, 4, 4, 20, 10, StaticData.MapArea, true, false);
            }
            int meeting = hero.Turn;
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
                    FieldPlay.ClearAndReturn(game, elder, 150, avoidTraps: true, requireXP: false, fightFume: true);
            } finally {
                FieldPlay.AfterAction = previous;
            }
            Assert.IsTrue(moved);
            Assert.AreEqual(volleyHP, hpAfterVolley, "Fume HP after 16 arrows");
            Assert.AreEqual(CreatureState.Dead, fume.State, "A clear field alone does not prove a kill");
            Assert.AreSame(hero, fume.LastAttacker);
            Assert.AreEqual(pursuit, hero.Turn - meeting, "Pursuit, fight and return");
            Assert.AreEqual(20, hero.HPCur);
            Assert.AreEqual(arrowsLeft > 0 ? 4 : 0, hero.Experience);
            int remaining = hero.FindItem("Arrow")?.Count ?? 0;
            Assert.AreEqual(arrowsLeft, remaining);
            Assert.AreEqual(arrowsLeft > 0 ? 12 : 9, ice.Bonus);
            Assert.AreEqual(elderHP, elder.HPCur);
            Assert.IsTrue(hero.IsNear(elder.Location));
            Assert.IsTrue(elder.FieldCleared);
            Console.WriteLine("{0}: {1} extra shopping turns, return {2}, HP {3}, XP {4}, arrows {5}/{6}, Ice {7}, coins {8}",
                restock ? "Restock" : "Ice", departure - start, hero.Turn, hero.HPCur, hero.Experience,
                remaining, ammo, ice.Bonus, hero.Money);

            DialogScenarios.RequireSwords(elder, hero, 1, 0);
            Assert.IsTrue(DialogScript.Check(elder, hero, DialogScenarios.RequiredText(reward.ParentNode, "Condition")));
            Assert.IsTrue(DialogScript.Check(elder, hero, DialogScenarios.RequiredText(reward, "Condition")));
            Assert.IsTrue(DialogScript.Check(elder, hero, DialogScenarios.RequiredText(reward, "Action")));
            DialogScenarios.RequireSwords(elder, hero, 0, 1);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
