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
        private sealed class ContactRoll(int roll) : Random(12)
        {
            public override int Next(int maxValue) => maxValue == 101 ? roll : base.Next(maxValue);
        }

        [Test]
        public void GorgetChangesIridornAccuracyButLandedHitsStillDealPhysicalDamage()
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            foreach (bool wear in new[] { false, true })
            foreach (int roll in new[] { 0, 23 }) {
                using var game = TravelTests.Load();
                var hero = game.Player;
                hero.DropAll();
                hero.ArmorClass = 0;
                hero.SetAbility(AbilityID.Ab_Parry, 0);
                var gorget = TestWorld.SpawnItem(hero, "Gorget", 1, true);
                gorget.State = ItemState.is_Normal;
                gorget.Bonus = 0;
                if (wear) VillageShop.Equip(game, gorget, true);
                Assert.AreEqual(wear ? 2 : 0, hero.ArmorClass);
                var foe = hero.CurrentField.AddCreature(hero.PosX - 1, hero.PosY, game.FindDataEntry("Iridorn").GUID);
                Assert.AreEqual(25, foe.ToHit);
                int hp = hero.HPCur;
                bool hit;
                using (new SeededEngine(new ContactRoll(roll)))
                    hit = foe.AttackTo(AttackKind.Melee, hero, null, null);
                Assert.AreEqual(!wear || roll == 0, hit);
                if (hit) Assert.That(hp - hero.HPCur, Is.InRange(5, 8));
                else Assert.AreEqual(hp, hero.HPCur);
                Assert.AreEqual(CreatureState.Alive, hero.State);
                Assert.AreEqual(wear, gorget.InUse);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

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
