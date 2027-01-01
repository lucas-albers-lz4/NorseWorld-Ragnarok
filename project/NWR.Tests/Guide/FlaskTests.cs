using System;
using NUnit.Framework;
using NWR.Database;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class FlaskTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        // Printed p. 22 describes a 21–60 liquid-fire projectile. The database
        // supplies an empty container. Stage water as a contents control only.
        [Test]
        public void EmptyAndLoadedFlasksCannotPrepareAShotAndSurviveDropAndPickup()
        {
            using var seed = new SeededEngine(58);
            foreach (bool loaded in new[] { false, true }) {
                SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
                using var game = TravelTests.Load();
                var hero = game.Player;
                VillageShop.Equip(game, hero.PrimaryWeapon, false);
                var flask = TestWorld.SpawnItem(hero, "Flask", 1, true);
                Assert.AreEqual(0, flask.Contents.Count);
                if (loaded) TestWorld.SpawnItemInContainer(flask, "Potion_DrinkingWater", 1);
                Check(hero, flask, loaded);

                Act(game, CreatureAction.caItemDrop, flask.UID);
                Assert.IsNull(hero.FindItem("Flask"));
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                hero = game.Player;
                Assert.IsNull(hero.FindItem("Flask"));
                flask = (Item)hero.CurrentField.Items.FindByCLSID(GlobalVars.iid_Flask);
                Assert.IsNotNull(flask);
                Assert.AreEqual(hero.Location, flask.Location);
                CheckContents(flask, loaded);
                Act(game, CreatureAction.caItemPickup, flask.UID);
                Assert.AreSame(flask, hero.FindItem("Flask"));
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                hero = game.Player;
                Check(hero, hero.FindItem("Flask"), loaded);
                Assert.IsNull(hero.CurrentField.Items.FindByCLSID(GlobalVars.iid_Flask));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        private static void Check(Player hero, Item flask, bool loaded)
        {
            Assert.IsNotNull(flask);
            Assert.AreSame(hero, flask.Owner);
            CheckContents(flask, loaded);
            int turn = hero.Turn;
            Assert.IsFalse(flask.Flags.Contains(ItemFlags.if_ThrowWeapon));
            Assert.AreEqual(0, flask.Damage);
            Assert.IsFalse(hero.CanBeUsed(flask));
            Assert.IsFalse(hero.TryPrepareShot(out _, out var projectile, out _, out int error));
            Assert.IsNull(projectile);
            Assert.AreEqual(RS.rs_WeaponNotChoosed, error);
            Assert.AreEqual(turn, hero.Turn);
        }

        private static void CheckContents(Item flask, bool loaded)
        {
            Assert.IsTrue(flask.Container);
            Assert.AreEqual(loaded ? 1 : 0, flask.Contents.Count);
            if (!loaded) return;
            var water = (Item)flask.Contents[0];
            Assert.AreEqual("Potion_DrinkingWater", water.Entry.Sign);
            Assert.AreEqual(1, water.Count);
            Assert.IsTrue(water.Identified);
        }
    }
}
