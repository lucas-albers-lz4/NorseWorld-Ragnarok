using System;
using NUnit.Framework;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class GungnirThrowTests
    {
        // Guide p. 22 calls the spear Gungir. Compare the same throw at the
        // listed requirements and one point below each, with the other fixed.
        [Test]
        public void Gungnir_ThrowsAtAndBelowTheListedRequirements()
        {
            Assert.Greater(Throw(level: 35, strength: 35, spear: 0, armor: 0), 0);
            Assert.Greater(Throw(level: 34, strength: 35, spear: 0, armor: 0), 0);
            Assert.Greater(Throw(level: 35, strength: 34, spear: 0, armor: 0), 0);
        }

        [Test]
        public void Gungnir_SpearTrainingImprovesAccuracyWithoutChangingTheDamageRoll()
        {
            int untrained = Throw(35, 35, spear: 0, armor: 0);
            int trained = Throw(35, 35, spear: 90, armor: 0);
            Assert.Greater(untrained, 0);
            Assert.AreEqual(untrained, trained);
            // The same roll now falls between the two hit chances.
            Assert.AreEqual(0, Throw(35, 35, spear: 0, armor: 83));
            Assert.AreEqual(trained, Throw(35, 35, spear: 90, armor: 83));
            Assert.AreEqual(0, Throw(35, 35, spear: 90, armor: 150));
        }

        private static int Throw(int level, int strength, int spear, int armor)
        {
            using var seed = new SeededEngine(59);
            var root = AppDomain.CurrentDomain.BaseDirectory;
            using var game = HarnessBootstrap.Init(root);
            const int slot = SaveLoadScenarios.TestSlot;
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
            game.LoadGame(slot);
            var hero = game.Player;
            hero.DropAll();
            hero.Level = level;
            hero.Strength = strength;
            hero.Luck = 10;
            var field = game.GetField(GlobalVars.Layer_Midgard, 1, 1);
            TestWorld.ClearCreatures(field);
            for (int x = 5; x <= 9; x++) {
                var tile = field.GetTile(x, 8);
                tile.Background = PlaceID.pid_Floor;
                tile.Foreground = (ushort)PlaceID.pid_Undefined;
            }
            hero.TransferTo(GlobalVars.Layer_Midgard, 1, 1, 5, 8, StaticData.MapArea, true, false);
            var weapon = TestWorld.SpawnItem(hero, "Gungnir", 1, true);
            weapon.State = ItemState.is_Normal;
            Act(game, CreatureAction.caItemWear, weapon.UID);
            Assert.AreSame(weapon, hero.PrimaryWeapon);
            hero.SetAbility(AbilityID.Ab_Spear, spear);
            hero.SetAbility(AbilityID.Ab_Marksman, 0);
            var target = game.AddCreatureEx(hero.LayerID, 1, 1, 9, 8, game.FindDataEntry("Rat").GUID);
            target.HPMax = target.HPCur = 200;
            target.ArmorClass = armor;
            target.SetAbility(AbilityID.Ab_Parry, 0);
            Assert.AreEqual(level, hero.Level);
            Assert.AreEqual(strength, hero.Strength);
            Assert.AreEqual(spear, hero.GetAbility(AbilityID.Ab_Spear));

            // Replay the weapon's own damage roll independently, before the
            // attack, so changes to the item table need no copied constants.
            int baseDamage;
            using (new SeededEngine(0)) baseDamage = weapon.Damage;
            int bonus = (int)Math.Round(strength / 14.0 + hero.Luck / 40.0 + level / 6.0);
            int turn = hero.Turn;
            int dir = Directions.GetDirByCoords(5, 8, 9, 8);
            using (new SeededEngine(0))
                game.DoPlayerAction(CreatureAction.caAttackShoot, dir);
            Assert.AreSame(hero, target.LastAttacker);
            int damage = 200 - target.HPCur;
            if (damage > 0) Assert.AreEqual(baseDamage + weapon.Bonus + bonus, damage);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn);
            Assert.AreSame(weapon, hero.PrimaryWeapon);
            Assert.AreSame(hero, weapon.Owner);
            Assert.IsTrue(weapon.InUse);
            Assert.AreEqual(1, CountItems(hero, "Gungnir"));
            Assert.IsNull(field.Items.FindByCLSID(GlobalVars.iid_Gungnir));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            return damage;
        }
    }
}
