using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class ThokkRouteTests
    {
        [Test]
        public void Viking_CapturesThokkWalksHomeAndDeliversHerSoulToHela()
        {
            const int slot = SaveLoadScenarios.TestSlot;
            using var seed = new SeededEngine(57);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", slot);
            using var game = TravelTests.Load(slot);
            var hero = game.Player;
            var home = hero.CurrentField.GetLayerTileCoords(hero.Location);
            var thokk = game.FindCreature(GlobalVars.cid_Thokk);
            Assert.AreSame(game.GetField(GlobalVars.Layer_Midgard, 4, 4), thokk.CurrentField);
            Assert.AreEqual("Viking", hero.Entry.Sign);
            foreach (var sign in new[] { "LeatherArmor", "Mace", "Ring_SoulTrapping" })
                Assert.IsTrue(hero.FindItem(sign).InUse, sign);
            Assert.AreEqual(0, hero.FindItem("Ring_SoulTrapping").Bonus);

            // Use known positions, but let Thokk roam. A neutral creature's
            // occupied square need not be walkable. Approach a neighbor instead.
            while (thokk.State == CreatureState.Alive) {
                Assert.Less(hero.Turn, 350, "Could not defeat Thokk");
                if (hero.CurrentField == thokk.CurrentField && hero.IsNear(thokk.Location)) {
                    Act(game, CreatureAction.caAttackMelee,
                        Directions.GetDirByCoords(hero.PosX, hero.PosY, thokk.PosX, thokk.PosY));
                } else {
                    var goal = thokk.CurrentField.GetLayerTileCoords(thokk.Location);
                    int dir = FieldPlay.StepTowards(hero, goal,
                        (x, y) => Math.Abs(x - goal.X) <= 1 && Math.Abs(y - goal.Y) <= 1 ? 0 : -1,
                        askPassage: true);
                    Assert.AreNotEqual(Directions.DtNone, dir);
                    Act(game, CreatureAction.caMove, dir);
                }
            }
            Assert.AreEqual(CreatureState.Dead, thokk.State);
            Assert.AreSame(hero, thokk.LastAttacker);
            Assert.IsTrue(game.ThokkRemovalPending);
            int won = hero.Turn;
            game.SaveGame(slot);
            game.LoadGame(slot);
            hero = game.Player;
            Assert.AreEqual(won, hero.Turn);
            Assert.IsTrue(game.ThokkRemovalPending);
            var ring = hero.FindItem("Ring_SoulTrapping");
            Assert.AreEqual(GlobalVars.cid_Thokk, ring.Bonus);
            Act(game, CreatureAction.caItemRemove, ring.UID);
            Assert.IsFalse(game.ThokkRemovalPending);
            Assert.IsFalse(ring.InUse);
            OdinRoute.Walk(hero, home, askPassage: true);
            game.SaveGame(slot);
            game.LoadGame(slot);
            hero = game.Player;
            Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
            Assert.AreEqual(home, hero.CurrentField.GetLayerTileCoords(hero.Location));
            Assert.AreEqual(1, CountItems(hero, "Ring_SoulTrapping"));
            ring = hero.FindItem("Ring_SoulTrapping");
            Assert.AreSame(hero, ring.Owner);
            Assert.IsFalse(ring.InUse);
            Assert.AreEqual(GlobalVars.cid_Thokk, ring.Bonus);
            Assert.IsNull(game.FindCreature(GlobalVars.cid_Balder));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            Console.WriteLine($"Captured Thokk on turn {won}, home on turn {hero.Turn} with {hero.HPCur} HP");
            DeliverSoul(game);
        }

        private static void DeliverSoul(NWGameSpace game)
        {
            // Use the same Viking and world. Confused Traveling can reach
            // other layers. Select two landing rolls, keeping all inhabitants.
            using var hunt = new SeededEngine(58);
            var hero = game.Player;
            Assert.AreEqual(1000, hero.Money);
            using (new SeededEngine(2))
                VillageShop.Pay(hero, VillageShop.FindSupply(game, "Potion_Mead", 160));
            Assert.AreEqual(940, hero.Money);
            var forest = game.GetField(GlobalVars.Layer_Midgard, 2, 3);
            var kobold = (NWCreature)forest.FindCreature(64, 13);
            Assert.AreEqual("Kobold", kobold.Entry.Sign);
            var scroll = kobold.FindItem("Scroll_Traveling");
            Assert.IsNotNull(scroll);
            HuntForLoot(game, kobold);
            Assert.AreSame(forest, scroll.Owner);
            WalkTo(hero, scroll.PosX, scroll.PosY);
            Collect(hero, scroll);
            Assert.AreEqual(GlobalVars.cid_Thokk, hero.FindItem("Ring_SoulTrapping").Bonus);
            TravelConfused(game, 393, GlobalVars.Layer_Asgard);
            Act(game, CreatureAction.caItemUse, hero.FindItem("Potion_Curing").UID);
            Assert.IsFalse(hero.Confused);
            WalkTo(hero, 40, 11, 90);
            Act(game, CreatureAction.caMove, Directions.DtZenith);
            Assert.AreEqual(GlobalVars.Layer_GodsFortress, hero.LayerID);
            Console.WriteLine($"Reached the fortress on turn {hero.Turn} with {hero.HPCur} HP");

            // Collect fortress supplies and spend three charges from the
            // four-charge wand. Keep the original village checkpoint intact.
            CollectAt(hero, "Scroll_Traveling", 35, 14);
            WalkTo(hero, 37, 5);
            WalkTo(hero, 47, 5);
            CollectAt(hero, "Potion_Curing", 44, 14);
            WalkTo(hero, 47, 5);
            WalkTo(hero, 60, 5);
            WalkTo(hero, 56, 16);
            var wand = PickUpWand(hero, 56, stage: false);
            Wish(hero, wand, "ring of insulation", spendTurn: true);
            Wish(hero, wand, "mead", spendTurn: true);
            Wish(hero, wand, "potion of invulnerability", spendTurn: true);
            Assert.AreEqual(1, wand.Bonus);
            Act(game, CreatureAction.caItemWear, hero.FindItem("Ring_Insulation").UID);
            Assert.Greater(hero.GetAbility(AbilityID.Resist_Cold), 0);
            DrinkProtection(game);
            Assert.IsNull(game.FindCreature(GlobalVars.cid_Balder));
            TravelConfused(game, 368, GlobalVars.Layer_Niflheim);
            Assert.AreSame(game.FindCreature(GlobalVars.cid_Hela).CurrentField, hero.CurrentField);
            Console.WriteLine($"Reached Hela's field on turn {hero.Turn} at {hero.Location}");
            Assert.AreEqual(GlobalVars.cid_Thokk, hero.FindItem("Ring_SoulTrapping").Bonus);
            Assert.IsNull(game.FindCreature(GlobalVars.cid_Balder));
            Act(game, CreatureAction.caItemUse, hero.FindItem("Potion_Curing").UID);
            Assert.IsFalse(hero.Confused);
            CheckSoulDelivery(game, GlobalVars.cid_Thokk, accepted: true);
            int delivered = hero.Turn;
            game.SaveGame(9);
            game.LoadGame(9);
            Assert.AreEqual(delivered, game.Player.Turn);
            Assert.AreEqual(CreatureState.Alive, game.Player.State);
            Assert.AreEqual(940, game.Player.Money);
            Assert.AreEqual(1, game.Player.FindItem("Wand_Wishing").Bonus);
            CheckSoulDelivery(game, GlobalVars.cid_Thokk, accepted: true);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            Console.WriteLine($"Balder free on turn {delivered}, Viking has {game.Player.HPCur} HP");
        }

        private static void TravelConfused(NWGameSpace game, int roll, int layer)
        {
            var hero = game.Player;
            Assert.IsFalse(hero.Confused);
            var scroll = hero.FindItem("Scroll_Traveling");
            Assert.AreEqual(ItemState.is_Normal, scroll.State);
            Act(game, CreatureAction.caItemUse, hero.FindItem("Potion_Mead").UID);
            Assert.IsTrue(hero.Confused);
            using (new SeededEngine(roll)) Act(game, CreatureAction.caItemUse, scroll.UID);
            Assert.AreEqual(layer, hero.LayerID);
            Assert.IsNull(hero.FindItem("Scroll_Traveling"));
            Assert.IsNull(hero.FindItem("Potion_Mead"));
        }
    }
}
