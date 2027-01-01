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
    public class MushroomHazardTests
    {
        private static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            var game = TravelTests.Load();
            game.Player.Satiety = 1000;
            return game;
        }

        // Guide p. 24 gives ten turns until starvation. The current mushroom
        // blocks passive healing but leaves the ordinary hunger clock running.
        [Test]
        public void WhiteMushroomWitheringSurvivesReloadAndEndsNaturallyOrWithCuring()
        {
            using var seed = new SeededEngine(58);
            using var game = Start();
            var hero = game.Player;
            hero.Strength = 12; // Exactly one HP recovered per healthy turn.
            hero.HPCur = 15;
            var meal = TestWorld.SpawnItem(hero, "WhiteMushroom", 1, true);
            Assert.AreEqual(ItemState.is_Normal, meal.State);
            int start = hero.Turn;
            Act(game, CreatureAction.caItemUse, meal.UID);
            Assert.IsNull(hero.FindItem("WhiteMushroom"));
            Assert.AreEqual(1000, hero.Satiety);
            Assert.AreEqual(15, hero.HPCur);
            int remaining = hero.Effects.FindEffectByID(EffectID.eid_Withered).Duration;
            Assert.That(remaining, Is.InRange(19, 29));
            Console.WriteLine($"White mushroom left {remaining} turns of Withered after eating.");
            game.SaveGame(9);
            game.LoadGame(9);
            hero = game.Player;
            Assert.IsNull(hero.FindItem("WhiteMushroom"));
            Assert.AreEqual(remaining, hero.Effects.FindEffectByID(EffectID.eid_Withered).Duration);
            for (int tick = 1; tick <= remaining; tick++) {
                Act(game, CreatureAction.caWait, 0);
                Assert.AreEqual(start + 1 + tick, hero.Turn);
                Assert.AreEqual(1000 - tick, hero.Satiety);
                var effect = hero.Effects.FindEffectByID(EffectID.eid_Withered);
                if (tick < remaining) {
                    Assert.AreEqual(remaining - tick, effect.Duration);
                    Assert.AreEqual(15, hero.HPCur);
                } else {
                    Assert.IsNull(effect);
                    Assert.AreEqual(16, hero.HPCur);
                }
            }

            game.LoadGame(9);
            hero = game.Player;
            var food = hero.FindItem("FoodRation") ?? TestWorld.SpawnItem(hero, "FoodRation", 1, true);
            Act(game, CreatureAction.caItemUse, food.UID);
            Assert.AreEqual(1199, hero.Satiety);
            Assert.AreEqual(15, hero.HPCur);
            Assert.AreEqual(remaining - 1, hero.Effects.FindEffectByID(EffectID.eid_Withered).Duration);
            var cure = TestWorld.SpawnItem(hero, "Potion_Curing", 1, true);
            Act(game, CreatureAction.caItemUse, cure.UID);
            Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Withered));
            Assert.Greater(hero.HPCur, 15);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        // A reload must not be the reason the guide's delayed 30–40 HP loss is absent.
        [Test]
        public void MottledMushroomAddsFoodWithoutDelayedDamageOverFortyTurns()
        {
            foreach (bool reload in new[] { false, true }) {
                using var seed = new SeededEngine(58);
                using var game = Start();
                var hero = game.Player;
                var meal = TestWorld.SpawnItem(hero, "MottledMushroom", 1, true);
                Assert.AreEqual(ItemState.is_Normal, meal.State);
                int hp = hero.HPCur, start = hero.Turn;
                Act(game, CreatureAction.caItemUse, meal.UID);
                Assert.AreEqual(hp, hero.HPCur);
                Assert.AreEqual(1004, hero.Satiety);
                if (reload) {
                    game.SaveGame(9);
                    game.LoadGame(9);
                    hero = game.Player;
                    Assert.AreEqual(hp, hero.HPCur);
                    Assert.AreEqual(1004, hero.Satiety);
                }
                Assert.IsNull(hero.FindItem("MottledMushroom"));
                for (int tick = 1; tick <= 40; tick++) {
                    Act(game, CreatureAction.caWait, 0);
                    Assert.AreEqual(start + 1 + tick, hero.Turn);
                    Assert.AreEqual(hp, hero.HPCur);
                    Assert.AreEqual(1004 - tick, hero.Satiety);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
