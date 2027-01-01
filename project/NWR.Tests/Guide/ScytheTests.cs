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
    public class ScytheTests
    {
        [Test]
        public void HelaStartsWithoutTheScytheButAStagedCopyWorksAfterReload()
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            using var game = TravelTests.Load();
            var hela = game.FindCreature(GlobalVars.cid_Hela);
            Assert.IsNotNull(hela);
            Assert.IsNull(hela.FindItem("Scythe"));

            // Isolate combat from the unresolved acquisition route on p. 21.
            var hero = game.Player;
            VillageShop.Equip(game, hero.PrimaryWeapon, false);
            int min = hero.DBMin, max = hero.DBMax;
            var scythe = TestWorld.SpawnItem(hero, "Scythe", 1, true);
            scythe.State = ItemState.is_Normal;
            VillageShop.Equip(game, scythe, true);
            Assert.AreSame(scythe, hero.PrimaryWeapon);
            Assert.AreEqual(min + 60, hero.DBMin);
            Assert.AreEqual(max + 360, hero.DBMax);

            game.SaveGame(9);
            game.LoadGame(9);
            hero = game.Player;
            Assert.AreEqual(1, CountItems(hero, "Scythe"));
            Assert.AreSame(hero.FindItem("Scythe"), hero.PrimaryWeapon);
            Assert.AreEqual(min + 60, hero.DBMin);
            Assert.AreEqual(max + 360, hero.DBMax);
            var rat = hero.CurrentField.AddCreature(hero.PosX - 1, hero.PosY, game.FindDataEntry("Rat").GUID);
            rat.HPMax = rat.HPCur = 500;
            int turn = hero.Turn;
            using (new SeededEngine(12))
                game.DoPlayerAction(CreatureAction.caAttackMelee, Directions.DtWest);
            Assert.That(500 - rat.HPCur, Is.InRange(min + 60, max + 360));
            Assert.AreSame(hero, rat.LastAttacker);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn);
            VillageShop.Equip(game, hero.PrimaryWeapon, false);
            Assert.AreEqual(min, hero.DBMin);
            Assert.AreEqual(max, hero.DBMax);
            int swords = CountItems(hero, "BlackSword");
            var wand = PickUpWand(hero, 56);
            Wish(hero, wand, "Scythe");
            Assert.AreEqual(1, CountItems(hero, "Scythe"));
            Assert.AreEqual(swords + 1, CountItems(hero, "BlackSword"));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
