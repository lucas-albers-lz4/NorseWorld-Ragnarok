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
    // No named Katana or Weaponmaster class. Sword_4 is the generic sword
    // matching the 13–25 range on printed p. 21. Compare Long Blade training
    // with another one-handed sword without assuming either DOS identity.
    [TestFixture]
    public class KatanaTests
    {
        private sealed class StrikeRoll(int width, int roll, bool high) : Random(58)
        {
            public override int Next(int maxValue) =>
                maxValue == width ? (high ? width - 1 : 0) : maxValue == 101 ? roll : base.Next(maxValue);
        }

        [Test]
        public void MatchingSwordHasTheSameDamageAtBothTrainingLevels()
        {
            using var seed = new SeededEngine(58);
            foreach (int training in new[] { 0, 100 }) {
                Assert.AreEqual(28, Strike("Sword_4", training, 0, false));
                Assert.AreEqual(50, Strike("Sword_4", training, 0, true));
            }
        }

        [Test]
        public void TrainingImprovesAccuracyForBothSwords()
        {
            // With 50 base to-hit, a roll of 55 separates the two skill levels.
            using var seed = new SeededEngine(58);
            foreach (string sign in new[] { "Sword_1", "Sword_4" }) {
                Assert.AreEqual(0, Strike(sign, 0, 55, false));
                Assert.AreEqual(sign == "Sword_1" ? 19 : 28, Strike(sign, 100, 55, false));
            }
        }

        private static int Strike(string sign, int training, int roll, bool high)
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            using var game = TravelTests.Load();
            var hero = game.Player;
            VillageShop.Equip(game, hero.PrimaryWeapon, false);
            hero.Strength = 18;
            hero.ToHit = 50;
            hero.SetAbility(AbilityID.Ab_LongBlade, training);
            int min = hero.DBMin, max = hero.DBMax;
            var sword = TestWorld.SpawnItem(hero, sign, 1, true);
            sword.State = ItemState.is_Normal;
            VillageShop.Equip(game, sword, true);
            Assert.AreSame(sword, hero.PrimaryWeapon);
            Assert.AreEqual(AbilityID.Ab_LongBlade, hero.GetActionAbility(CreatureAction.caAttackMelee, sword));
            Assert.AreEqual(training, hero.GetAbility(AbilityID.Ab_LongBlade));
            Assert.AreEqual(sign == "Sword_1" ? 4 : 13, hero.DBMin - min);
            Assert.AreEqual(sign == "Sword_1" ? 12 : 25, hero.DBMax - max);

            var rat = hero.CurrentField.AddCreature(hero.PosX - 1, hero.PosY, game.FindDataEntry("Rat").GUID);
            rat.HPMax = rat.HPCur = 100;
            rat.ArmorClass = 0;
            rat.SetAbility(AbilityID.Ab_Parry, 0);
            int turn = hero.Turn;
            using (new SeededEngine(new StrikeRoll(hero.DBMax - hero.DBMin + 1, roll, high)))
                game.DoPlayerAction(CreatureAction.caAttackMelee, Directions.DtWest);
            int damage = 100 - rat.HPCur;
            Console.WriteLine($"{sign} Long Blade {training}, roll {roll}, damage {damage}");
            Assert.AreSame(hero, rat.LastAttacker);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            return damage;
        }
    }
}
