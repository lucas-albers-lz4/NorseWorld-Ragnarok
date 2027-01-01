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
    public class ArmorSlotTests
    {
        [Test]
        public void SixArmorPiecesStackAcrossSlotsAndComeOffAfterReload()
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            using var game = TravelTests.Load();
            var pieces = new[] {
                ("Helmet", BodypartType.bp_Head, 1),
                ("Gauntlets", BodypartType.bp_Hands, 2),
                ("LeatherBoots", BodypartType.bp_Feets, 0),
                ("Greaves", BodypartType.bp_Legs, 1),
                ("Bracers", BodypartType.bp_Arms, 1),
                ("Gorget", BodypartType.bp_Neck, 1)
            };
            var hero = game.Player;
            hero.DropAll();
            // Item.GetAttribute adds one defense even at bonus zero.
            int start = hero.ArmorClass, expected = start;
            foreach (var (sign, slot, defense) in pieces) {
                Assert.IsNull(hero.GetItemByEquipmentKind(slot), sign);
                var armor = TestWorld.SpawnItem(hero, sign, 1, true);
                armor.State = ItemState.is_Normal;
                armor.Bonus = 0;
                VillageShop.Equip(game, armor, true);
                Assert.AreSame(armor, hero.GetItemByEquipmentKind(slot), sign);
                expected += defense + 1;
                Assert.AreEqual(expected, hero.ArmorClass, sign);
            }
            game.SaveGame(9);
            game.LoadGame(9);
            hero = game.Player;
            Assert.AreEqual(expected, hero.ArmorClass);
            foreach (var (sign, slot, defense) in pieces) {
                var armor = hero.GetItemByEquipmentKind(slot);
                Assert.AreEqual(sign, armor.Entry.Sign);
                VillageShop.Equip(game, armor, false);
                Assert.IsNull(hero.GetItemByEquipmentKind(slot), sign);
                expected -= defense + 1;
                Assert.AreEqual(expected, hero.ArmorClass, sign);
            }
            Assert.AreEqual(start, hero.ArmorClass);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
