using System;
using NUnit.Framework;
using NWR.Game;
using NWR.Items;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class MeleeWeaponTests
    {
        private sealed class Endpoint(int width, bool high) : Random(58)
        {
            public override int Next(int maxValue) =>
                maxValue == width ? (high ? width - 1 : 0) : maxValue == 101 ? 0 : base.Next(maxValue);
        }

        private static void CheckWeapon(string sign, int low, int high)
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            using var game = TravelTests.Load();
            var hero = game.Player;
            VillageShop.Equip(game, hero.PrimaryWeapon, false);
            int min = hero.DBMin, max = hero.DBMax;
            var weapon = TestWorld.SpawnItem(hero, sign, 1, true);
            weapon.State = ItemState.is_Normal;
            weapon.Bonus = 0;
            VillageShop.Equip(game, weapon, true);
            Assert.AreSame(weapon, hero.PrimaryWeapon, sign);
            game.SaveGame(9);

            // Replay both endpoints from the same equipped checkpoint. A melee
            // strike with a throwable weapon must leave it in the hero's hand.
            foreach (bool upper in new[] { false, true }) {
                game.LoadGame(9);
                hero = game.Player;
                Assert.AreEqual(sign, hero.PrimaryWeapon.Entry.Sign);
                Assert.AreEqual(min + low, hero.DBMin, sign);
                Assert.AreEqual(max + high, hero.DBMax, sign);
                var rat = hero.CurrentField.AddCreature(hero.PosX - 1, hero.PosY, game.FindDataEntry("Rat").GUID);
                rat.HPMax = rat.HPCur = 200;
                int turn = hero.Turn;
                using (new SeededEngine(new Endpoint(hero.DBMax - hero.DBMin + 1, upper)))
                    game.DoPlayerAction(CreatureAction.caAttackMelee, Directions.DtWest);
                Assert.AreEqual(upper ? max + high : min + low, 200 - rat.HPCur, sign);
                Assert.AreSame(hero, rat.LastAttacker);
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.AreEqual(sign, hero.PrimaryWeapon.Entry.Sign);
                VillageShop.Equip(game, hero.PrimaryWeapon, false);
                Assert.AreEqual(min, hero.DBMin, sign);
                Assert.AreEqual(max, hero.DBMax, sign);
            }
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void WarHammerAndMaceRespectPlateTrainingAndLeaveTheArmorIntact()
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            foreach (string sign in new[] { "WarHammer", "Mace" })
            foreach (int skill in new[] { 0, 50 }) {
                using var game = TravelTests.Load();
                var hero = game.Player;
                VillageShop.Equip(game, hero.PrimaryWeapon, false);
                var weapon = TestWorld.SpawnItem(hero, sign, 1, true);
                weapon.State = ItemState.is_Normal;
                weapon.Bonus = 0;
                VillageShop.Equip(game, weapon, true);
                Assert.AreSame(weapon, hero.PrimaryWeapon);

                var target = hero.CurrentField.AddCreature(hero.PosX - 1, hero.PosY, GlobalVars.cid_Viking);
                var old = target.GetItemByEquipmentKind(BodypartType.bp_Torso);
                if (old != null) old.InUse = false;
                var plate = new Item(game, target) {
                    CLSID = game.FindDataEntry("PlateMail").GUID, Count = 1, Identified = true
                };
                target.AddItem(plate);
                plate.InUse = true;
                Assert.AreSame(plate, target.GetItemByEquipmentKind(BodypartType.bp_Torso));
                int armor = target.ArmorClass, bonus = plate.Bonus;
                Assert.Greater(armor, 0);
                target.HPMax = target.HPCur = 200;
                target.SetAbility(AbilityID.Ab_HeavyArmor, skill);
                int damage = hero.DBMax - skill / 10;
                using (new SeededEngine(new Endpoint(hero.DBMax - hero.DBMin + 1, true)))
                    game.DoPlayerAction(CreatureAction.caAttackMelee, Directions.DtWest);
                Assert.AreEqual(damage, 200 - target.HPCur, sign);
                Assert.AreEqual(skill + 1, target.GetAbility(AbilityID.Ab_HeavyArmor));
                Assert.AreSame(plate, target.GetItemByEquipmentKind(BodypartType.bp_Torso));
                Assert.AreEqual(bonus, plate.Bonus);
                Assert.AreEqual(armor, target.ArmorClass);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void TridentAndBattleAxeKeepTheirDamageAfterReload()
        {
            CheckWeapon("Trident", 8, 31);
            CheckWeapon("BattleAxe", 7, 22);
        }

        [Test]
        public void WarHammerAndSpearStayInHandDuringMelee()
        {
            CheckWeapon("WarHammer", 11, 20);
            CheckWeapon("CrudeSpear", 5, 8);
        }

        [Test]
        public void MaceKeepsItsDamageAfterReload()
        {
            CheckWeapon("Mace", 2, 8);
        }
    }
}
