using System;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class ColoredMushroomTests
    {
        private static readonly ItemState[] States = { ItemState.is_Normal, ItemState.is_Blessed, ItemState.is_Cursed };

        private static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            var game = TravelTests.Load();
            var hero = game.Player;
            hero.Satiety = 1000;
            hero.Strength = 11; // One HP per turn at 11, zero at 10 after rounding.
            hero.HPCur = hero.HPMax_Renamed - 2;
            return game;
        }

        private static void Eat(NWGameSpace game, string sign, ItemState state)
        {
            var hero = game.Player;
            var meal = TestWorld.SpawnItem(hero, sign, 1, true);
            meal.State = state;
            int turn = hero.Turn, hp = hero.HPCur, max = hero.HPMax_Renamed;
            bool green = sign == "GreenMushroom";
            game.DoPlayerAction(CreatureAction.caItemUse, meal.UID);
            // Separate immediate changes from the world's normal recovery tick.
            Assert.AreEqual(hp, hero.HPCur);
            Assert.AreEqual(green ? max + 1 : max, hero.HPMax_Renamed);
            Assert.AreEqual(green ? 11 : 10, hero.Strength);
            Assert.IsNull(hero.FindItem(sign));
            game.ProcessGameStep();

            void CheckMeal(Player player)
            {
                Assert.AreEqual(turn + 1, player.Turn);
                Assert.IsNull(player.FindItem(sign));
                Assert.AreEqual(green ? 1009 : 1000, player.Satiety);
                Assert.AreEqual(green ? hp + 1 : hp, player.HPCur);
                Assert.AreEqual(green ? max + 1 : max, player.HPMax_Renamed);
                Assert.AreEqual(green ? 11 : 10, player.Strength);
            }
            CheckMeal(hero);
            game.SaveGame(9);
            game.LoadGame(9);
            CheckMeal(game.Player);
        }

        [Test]
        public void GreenAddsCapacityImmediatelyAndOrdinaryHealingFillsItAfterReload()
        {
            foreach (var state in States) {
                using var seed = new SeededEngine(58);
                using var game = Start();
                int max = game.Player.HPMax_Renamed;
                Eat(game, "GreenMushroom", state);
                for (int i = 1; i <= 3; i++) {
                    Act(game, CreatureAction.caWait, 0);
                    Assert.AreEqual(max + 1, game.Player.HPMax_Renamed);
                    Assert.AreEqual(i == 1 ? max : max + 1, game.Player.HPCur);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void PoisonResistanceDoesNotPreventYellowStrengthLoss()
        {
            using var seed = new SeededEngine(58);
            using var game = Start();
            game.Player.SetAbility(AbilityID.Resist_Poison, 100);
            Assert.IsFalse(game.Player.HasAffect(EffectID.eid_StrengthReduce));
            Eat(game, "YellowMushroom", ItemState.is_Normal);
            Assert.AreEqual(100, game.Player.GetAbility(AbilityID.Resist_Poison));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void YellowReducesStrengthAndRecoveryUntilStrengthIsRestored()
        {
            foreach (var state in States) {
                using var seed = new SeededEngine(58);
                using var game = Start();
                int hp = game.Player.HPCur;
                Eat(game, "YellowMushroom", state);
                var hero = game.Player;
                Act(game, CreatureAction.caWait, 0);
                Assert.AreEqual(10, hero.Strength);
                Assert.AreEqual(hp, hero.HPCur);
                var potion = TestWorld.SpawnItem(hero, "Potion_Strength", 1, true);
                Assert.AreEqual(ItemState.is_Normal, potion.State);
                Act(game, CreatureAction.caItemUse, potion.UID);
                Assert.AreEqual(11, hero.Strength);
                Assert.AreEqual(hp + 1, hero.HPCur);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
