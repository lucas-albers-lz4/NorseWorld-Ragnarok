using System;
using NUnit.Framework;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    // Printed p. 23. Supply the lost artifacts separately from finding them.
    [TestFixture]
    public class CrystalGloveTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        private static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            return TravelTests.Load();
        }

        private static Item Supply(Player hero, string sign)
        {
            var item = TestWorld.SpawnItem(hero, sign, 1, true);
            item.State = ItemState.is_Normal;
            item.Bonus = 0;
            return item;
        }

        private sealed class Endpoint(int width, bool high) : Random(58)
        {
            public override int Next(int maxValue) =>
                maxValue == width ? (high ? width - 1 : 0) : maxValue == 101 ? 0 : base.Next(maxValue);
        }

        [Test]
        public void GlovesLeaveBothEmptyHandAndMaceDamageUnchanged()
        {
            using var seed = new SeededEngine(58);
            foreach (bool armed in new[] { false, true })
            foreach (bool worn in new[] { false, true }) {
                using var game = Start();
                var hero = game.Player;
                if (!armed) VillageShop.Equip(game, hero.PrimaryWeapon, false);
                int min = hero.DBMin, max = hero.DBMax;
                Assert.AreEqual(armed ? 17 : 15, min);
                Assert.AreEqual(armed ? 33 : 25, max);
                var gloves = Supply(hero, "CrystalGloves");
                if (worn) VillageShop.Equip(game, gloves, true);
                game.SaveGame(Slot);
                foreach (bool high in new[] { false, true }) {
                    game.LoadGame(Slot);
                    hero = game.Player;
                    Assert.IsNull(hero.GetItemByEquipmentKind(BodypartType.bp_LHand));
                    if (armed) Assert.AreEqual("Mace", hero.PrimaryWeapon.Entry.Sign);
                    else Assert.IsNull(hero.PrimaryWeapon);
                    Assert.AreEqual(worn, hero.FindItem("CrystalGloves").InUse);
                    Assert.AreEqual(min, hero.DBMin);
                    Assert.AreEqual(max, hero.DBMax);
                    var rat = hero.CurrentField.AddCreature(hero.PosX - 1, hero.PosY, game.FindDataEntry("Rat").GUID);
                    rat.HPMax = rat.HPCur = 200;
                    int turn = hero.Turn;
                    using (new SeededEngine(new Endpoint(max - min + 1, high)))
                        game.DoPlayerAction(CreatureAction.caAttackMelee, Directions.DtWest);
                    Console.WriteLine($"Mace {armed}, gloves {worn}, damage {200 - rat.HPCur}");
                    Assert.AreSame(hero, rat.LastAttacker);
                    Assert.AreEqual(high ? max : min, 200 - rat.HPCur);
                    game.ProcessGameStep();
                    Assert.AreEqual(turn + 1, hero.Turn);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        // The guide lists AC 10 and 12. Item.GetAttribute adds one to
        // each database defense value (2 and 0) before equipping.
        [Test]
        public void GlovesAddThreeArmorAndBootsAddOneAcrossReload()
        {
            using var seed = new SeededEngine(58);
            using var game = Start();
            var hero = game.Player;
            int armor = hero.ArmorClass;
            VillageShop.Equip(game, Supply(hero, "NorseBoots"), true);
            Assert.AreEqual(armor + 1, hero.ArmorClass);
            VillageShop.Equip(game, Supply(hero, "CrystalGloves"), true);
            Assert.AreEqual(armor + 4, hero.ArmorClass);
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            hero = game.Player;
            var gloves = hero.FindItem("CrystalGloves");
            var boots = hero.FindItem("NorseBoots");
            Assert.AreSame(gloves, hero.GetItemByEquipmentKind(BodypartType.bp_Hands));
            Assert.AreSame(boots, hero.GetItemByEquipmentKind(BodypartType.bp_Feets));
            Assert.AreEqual(armor + 4, hero.ArmorClass);
            VillageShop.Equip(game, boots, false);
            Assert.AreEqual(armor + 3, hero.ArmorClass);
            VillageShop.Equip(game, gloves, false);
            Assert.AreEqual(armor, hero.ArmorClass);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
