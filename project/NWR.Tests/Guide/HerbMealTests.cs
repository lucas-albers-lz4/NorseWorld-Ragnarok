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
    public class HerbMealTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        [Test]
        public void Meals_CompareHungryAndNearFullConsumptionAcrossReload()
        {
            CompareMeals("FoodRation", 200);
            CompareMeals("GreenLump", 400);
            CompareMeals("StrangeHerb", 3000);
            CompareMeals("ClayLump", 15); // The guide lists zero nutrition for clay.
        }

        private static void CompareMeals(string sign, int nutrition)
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            using var game = TravelTests.Load();
            var hero = game.Player;
            var stack = hero.FindItem(sign) ?? TestWorld.SpawnItem(hero, sign, 2, true);
            stack.State = ItemState.is_Normal;
            stack.Count = 2;
            Assert.AreEqual(2, CountItems(hero, sign));
            Assert.AreEqual(3000, Player.SatietyMax);
            var messages = ((TestHost)GlobalVars.nwrHost).Messages;

            // Reach the actual hunger warning, then eat one from the stack.
            hero.Satiety = 201;
            messages.Clear();
            Act(game, CreatureAction.caWait, 0);
            Assert.AreEqual(200, hero.Satiety);
            CollectionAssert.Contains(messages, BaseLocale.GetStr(RS.rs_YouHungry));
            EatAndReload(1, Math.Min(200 + nutrition, Player.SatietyMax));

            // Only ten points fit. The remaining serving is spent in full.
            hero.Satiety = 2990;
            EatAndReload(0, Player.SatietyMax);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);

            void EatAndReload(int remaining, int filled)
            {
                var meal = hero.FindItem(sign);
                Assert.AreEqual(nutrition, meal.Satiety, sign);
                int turn = hero.Turn;
                messages.Clear();
                game.DoPlayerAction(CreatureAction.caItemUse, meal.UID);
                Assert.AreEqual(filled, hero.Satiety, sign);
                Assert.AreEqual(remaining, CountItems(hero, sign), sign);
                Assert.AreEqual(sign == "GreenLump", messages.Contains(BaseLocale.GetStr(RS.rs_LumpTastedWoefullyBad)));
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.AreEqual(filled - 1, hero.Satiety, sign);
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                hero = game.Player;
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.AreEqual(filled - 1, hero.Satiety, sign);
                Assert.AreEqual(remaining, CountItems(hero, sign), sign);
                if (remaining == 0) Assert.IsNull(hero.FindItem(sign));
                Act(game, CreatureAction.caWait, 0);
                Assert.AreEqual(filled - 2, hero.Satiety, sign);
            }
        }
    }
}
