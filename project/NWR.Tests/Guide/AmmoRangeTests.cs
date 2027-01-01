using System;
using NUnit.Framework;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class AmmoRangeTests
    {
        private static (int Range, bool Contact) Shoot(string bowSign, string ammoSign, int count, int distance)
        {
            using var seed = new SeededEngine(58);
            using var game = TravelTests.Load();
            var hero = game.Player;
            var field = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
            field.Creatures.Clear();
            field.Items.Clear();
            field.FillBackground(PlaceID.pid_Grass);
            field.FillForeground(PlaceID.pid_Undefined);
            hero.TransferTo(GlobalVars.Layer_Midgard, 4, 4, 10, 10, StaticData.MapArea, true, false);

            VillageShop.Equip(game, hero.PrimaryWeapon, false);
            var bow = TestWorld.SpawnItem(hero, bowSign, 1, true);
            var ammo = TestWorld.SpawnItem(hero, ammoSign, count, true);
            VillageShop.Equip(game, bow, true);
            VillageShop.Equip(game, ammo, true);
            Assert.AreSame(ammo, hero.GetWeaponAmmo(bow));
            hero.Strength = 18;
            var rat = field.AddCreature(hero.PosX + distance, hero.PosY, game.FindDataEntry("Rat").GUID);
            rat.HPMax = rat.HPCur = 100;
            int range = hero.GetWeaponRange(bow);
            int turn = hero.Turn;
            using (new SeededEngine(1))
                game.DoPlayerAction(CreatureAction.caAttackShoot, Directions.DtEast);
            // Contact includes a missed attack. No contact means the shot stopped short.
            bool contact = rat.LastAttacker == hero;
            Assert.AreEqual(count - 1, hero.GetAmmoCount(bow));
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            return (range, contact);
        }

        private static void Compare(string bow, string ammo, int stacked)
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            Assert.AreEqual((14, true), Shoot(bow, ammo, 1, 14));
            Assert.AreEqual((14, false), Shoot(bow, ammo, 1, 15));
            Assert.AreEqual((stacked, true), Shoot(bow, ammo, 24, stacked));
            Assert.AreEqual((stacked, false), Shoot(bow, ammo, 24, stacked + 1));
        }

        [Test]
        public void LongBowRangeDecreasesWithArrowCount() => Compare("LongBow", "Arrow", 11);

        [Test]
        public void CrossBowRangeDecreasesWithBoltCount() => Compare("CrossBow", "Bolt", 8);
    }
}
