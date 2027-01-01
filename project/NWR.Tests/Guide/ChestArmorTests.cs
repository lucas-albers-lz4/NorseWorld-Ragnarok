using System;
using NUnit.Framework;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class ChestArmorTests
    {
        [Test]
        public void OrdinaryTorsoArmorRetainsDefenseAndCarriedWeightAcrossSwapsAndReloads()
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            using var game = TravelTests.Load();
            var hero = game.Player;
            var leather = hero.FindItem("LeatherArmor");
            Assert.AreSame(leather, hero.GetItemByEquipmentKind(BodypartType.bp_Torso));
            VillageShop.Equip(game, leather, false);
            int bare = hero.ArmorClass;
            float pack = hero.TotalWeight - leather.Weight;

            // Guide p. 23 calls mithril weightless. It currently adds one weight unit.
            foreach (var (sign, listed, weight) in new[] {
                ("LeatherArmor", 1, 30), ("ScaleMail", 3, 40), ("ChainMail", 5, 50),
                ("BandedMail", 6, 53), ("PlateMail", 7, 80), ("MithrilMail", 10, 1)
            }) {
                // Item.GetAttribute adds one to the listed defense even at zero bonus.
                int defense = listed + 1;
                var armor = sign == "LeatherArmor" ? leather : TestWorld.SpawnItem(hero, sign, 1, true);
                Assert.AreEqual(listed, armor.Entry.Attributes[ItemAttribute.ia_Defense - 1], sign);
                Assert.AreEqual(0, armor.Bonus, sign);
                Assert.AreEqual(ItemState.is_Normal, armor.State, sign);
                Assert.AreEqual(weight, armor.Weight, sign);
                Assert.AreEqual(pack + weight, hero.TotalWeight, sign);
                VillageShop.Equip(game, armor, true);
                Assert.AreSame(armor, hero.GetItemByEquipmentKind(BodypartType.bp_Torso), sign);
                Assert.AreEqual(bare + defense, hero.ArmorClass, sign);
                Assert.AreEqual(pack + weight, hero.TotalWeight, sign);

                game.SaveGame(9);
                game.LoadGame(9);
                hero = game.Player;
                armor = hero.FindItem(sign);
                Assert.AreSame(armor, hero.GetItemByEquipmentKind(BodypartType.bp_Torso), sign);
                Assert.AreEqual(bare + defense, hero.ArmorClass, sign);
                Assert.AreEqual(pack + weight, hero.TotalWeight, sign);
                VillageShop.Equip(game, armor, false);
                Assert.IsNull(hero.GetItemByEquipmentKind(BodypartType.bp_Torso));
                Assert.AreEqual(bare, hero.ArmorClass, sign);
                Assert.AreEqual(pack + weight, hero.TotalWeight, sign);
                QuestAcquisitionTests.Act(game, CreatureAction.caItemDrop, armor.UID);
                Assert.AreEqual(pack, hero.TotalWeight, sign);
            }

            // Pick up two of the discarded pieces and try to occupy the same slot.
            var floor = hero.CurrentField.Items;
            var mithril = (Item)floor.FindByCLSID(game.FindDataEntry("MithrilMail").GUID);
            var plate = (Item)floor.FindByCLSID(game.FindDataEntry("PlateMail").GUID);
            Assert.AreEqual(hero.Location, mithril.Location);
            Assert.AreEqual(hero.Location, plate.Location);
            QuestAcquisitionTests.Act(game, CreatureAction.caItemPickup, mithril.UID);
            VillageShop.Equip(game, mithril, true);
            QuestAcquisitionTests.Act(game, CreatureAction.caItemPickup, plate.UID);
            Assert.AreEqual(pack + 81, hero.TotalWeight);
            Assert.IsFalse(hero.CanBeUsed(plate));
            QuestAcquisitionTests.Act(game, CreatureAction.caItemWear, plate.UID);
            Assert.IsFalse(plate.InUse);
            Assert.AreSame(mithril, hero.GetItemByEquipmentKind(BodypartType.bp_Torso));
            Assert.AreEqual(bare + 11, hero.ArmorClass);
            VillageShop.Equip(game, mithril, false);
            VillageShop.Equip(game, plate, true);
            Assert.AreEqual(bare + 8, hero.ArmorClass);
            game.SaveGame(10);
            game.LoadGame(10);
            hero = game.Player;
            Assert.IsFalse(hero.FindItem("MithrilMail").InUse);
            Assert.AreSame(hero.FindItem("PlateMail"), hero.GetItemByEquipmentKind(BodypartType.bp_Torso));
            Assert.AreEqual(bare + 8, hero.ArmorClass);
            Assert.AreEqual(pack + 81, hero.TotalWeight);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
