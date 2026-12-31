using System;
using NUnit.Framework;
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
        public void Viking_WalksToThokkAndBringsHerSoulHomeAfterReload()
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
        }
    }
}
