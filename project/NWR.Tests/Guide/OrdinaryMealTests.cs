using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class OrdinaryMealTests
    {
        [Test]
        public void FreshMealsGiveListedNutritionMinusOneTurnAcrossReloads()
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            using var game = TravelTests.Load();
            int food = game.Player.Satiety, turn = game.Player.Turn;
            int hp = game.Player.HPCur, morality = game.Player.Morality;

            foreach (var (sign, nutrition) in new[] {
                ("Bear", 14), ("BorgonVile", 13), ("Chameleon", 7),
                ("Dwarf", 11), ("Edgewort", 11), ("Elgar", 11)
            }) {
                // Stage one fresh body at a time so no later meal ages in inventory.
                var meal = TestWorld.SpawnItem(game.Player, "DeadBody", 1, true);
                var corpse = new NWCreature(game, null);
                corpse.InitEx(game.FindDataEntry(sign).GUID, true, false);
                corpse.State = CreatureState.Dead;
                corpse.Turn = -10;
                meal.Contents.Add(corpse);
                Assert.AreEqual(nutrition, meal.Satiety, sign);
                Act(game, CreatureAction.caItemUse, meal.UID);
                turn++;
                food += nutrition - 1;
                Assert.AreEqual(food, game.Player.Satiety, sign);
                Assert.IsNull(game.Player.FindItem("DeadBody"), sign);

                game.SaveGame(9);
                game.LoadGame(9);
                Assert.AreEqual(turn, game.Player.Turn, sign);
                Assert.AreEqual(food, game.Player.Satiety, sign);
                Assert.AreEqual(hp, game.Player.HPCur, sign);
                Assert.AreEqual(morality, game.Player.Morality, sign);
                Assert.IsNull(game.Player.FindItem("DeadBody"), sign);
            }
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
