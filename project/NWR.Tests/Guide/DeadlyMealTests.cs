using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class DeadlyMealTests
    {
        private sealed class PoisonRoll(int roll) : Random(58)
        {
            public override int Next(int maxValue) => maxValue == 101 ? roll : base.Next(maxValue);
        }

        internal static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            var game = TravelTests.Load();
            Assert.AreEqual(0, game.Player.GetAbility(AbilityID.Resist_Acid));
            Assert.AreEqual(0, game.Player.GetAbility(AbilityID.Resist_Poison));
            return game;
        }

        internal static void Eat(NWGameSpace game, string sign, int nutrition, int roll = 4)
        {
            var hero = game.Player;
            var meal = TestWorld.SpawnItem(hero, "DeadBody", 1, true);
            var body = new NWCreature(game, null);
            body.InitEx(game.FindDataEntry(sign).GUID, true, false);
            body.State = CreatureState.Dead;
            body.Turn = -10;
            meal.Contents.Add(body);
            Assert.AreEqual(nutrition, meal.Satiety);
            int food = hero.Satiety;
            using (new SeededEngine(new PoisonRoll(roll)))
                game.DoPlayerAction(CreatureAction.caItemUse, meal.UID);
            Assert.AreEqual(food + nutrition, hero.Satiety);
            Assert.IsNull(hero.FindItem("DeadBody"));
            Assert.AreEqual(-1, hero.CurrentField.Items.IndexOf(meal));
        }

        internal static Player Reload(NWGameSpace game, CreatureState expected)
        {
            Assert.AreEqual(expected, game.Player.State);
            int turn = game.Player.Turn, food = game.Player.Satiety;
            if (expected == CreatureState.Alive) {
                game.ProcessGameStep();
                turn++;
                food--;
            }
            game.SaveGame(9);
            game.LoadGame(9);
            var hero = game.Player;
            Assert.AreEqual(expected, hero.State);
            Assert.AreEqual(turn, hero.Turn);
            Assert.AreEqual(food, hero.Satiety);
            Assert.IsNull(hero.FindItem("DeadBody"));
            Assert.IsNull(hero.CurrentField.Items.FindByCLSID(GlobalVars.iid_DeadBody));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            return hero;
        }

        [Test]
        public void FyleischGormAndFatalGlardBypassSecondLife()
        {
            using var seed = new SeededEngine(58);
            foreach (var (sign, nutrition) in new[] { ("Fyleisch", 26), ("Gorm", 9), ("Glard", 2) }) {
                using var game = Start();
                var hero = game.Player;
                var potion = TestWorld.SpawnItem(hero, "Potion_SecondLife", 1, true);
                Act(game, CreatureAction.caItemUse, potion.UID);
                Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Immortal));
                // Test unrelated defenses. Glard roll 4 is just inside Chance(5).
                if (sign != "Glard") hero.SetAbility(AbilityID.Resist_Poison, 100);
                if (sign != "Gorm") hero.SetAbility(AbilityID.Resist_Acid, 100);
                Eat(game, sign, nutrition);
                Assert.AreEqual(CreatureState.Dead, hero.State, sign);
                Reload(game, CreatureState.Dead);
            }
        }

        [Test]
        public void AcidResistanceMakesGormAnOrdinaryMeal()
        {
            using var seed = new SeededEngine(58);
            using var game = Start();
            var hero = game.Player;
            hero.SetAbility(AbilityID.Resist_Acid, 1);
            int hp = hero.HPCur;
            Eat(game, "Gorm", 9);
            Assert.AreEqual(hp, hero.HPCur);
            Assert.AreEqual(1, Reload(game, CreatureState.Alive).GetAbility(AbilityID.Resist_Acid));
        }

        [Test]
        public void SecondLifeCanStopTheSeparateGlardDamageAtOneHP()
        {
            using var seed = new SeededEngine(58);
            foreach (bool protectedHero in new[] { false, true }) {
                using var game = Start();
                var hero = game.Player;
                if (protectedHero) {
                    var potion = TestWorld.SpawnItem(hero, "Potion_SecondLife", 1, true);
                    Act(game, CreatureAction.caItemUse, potion.UID);
                    Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Immortal));
                }
                hero.HPCur = 1;
                Eat(game, "Glard", 2, 5);
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Immortal));
                if (protectedHero) Assert.AreEqual(1, hero.HPCur);
                Reload(game, protectedHero ? CreatureState.Alive : CreatureState.Dead);
            }
        }

        [Test]
        public void SurvivingGlardInoculatesAgainstAnotherOtherwiseFatalMeal()
        {
            using var seed = new SeededEngine(58);
            using var game = Start();
            var hero = game.Player;
            int hp = hero.HPCur, strength = hero.Strength;
            Eat(game, "Glard", 2, 5);
            Assert.That(hp - hero.HPCur, Is.InRange(2, 15));
            hero = Reload(game, CreatureState.Alive);
            Assert.AreEqual(1, hero.GetAbility(AbilityID.Resist_Poison));
            Assert.AreEqual(strength - 1, hero.Strength);
            Assert.IsTrue(hero.Confused);
            Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Poisoned));
            int left = hero.Effects.FindEffectByID(EffectID.eid_Confusion).Duration;
            Assert.That(left, Is.InRange(4, 14));
            for (int i = 0; i < left; i++) Act(game, CreatureAction.caWait, 0);
            Assert.IsFalse(hero.Confused);
            hp = hero.HPCur;
            Eat(game, "Glard", 2, 4);
            Assert.AreEqual(hp, hero.HPCur);
            Assert.IsFalse(hero.Confused);
            hero = Reload(game, CreatureState.Alive);
            Assert.AreEqual(1, hero.GetAbility(AbilityID.Resist_Poison));
            Assert.AreEqual(strength - 1, hero.Strength);
        }
    }
}
