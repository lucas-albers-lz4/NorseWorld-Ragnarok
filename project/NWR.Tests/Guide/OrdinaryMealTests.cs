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
            CheckMeals(new[] {
                ("Bear", 14), ("BorgonVile", 13), ("Chameleon", 7),
                ("Dwarf", 11), ("Edgewort", 11), ("Elgar", 11)
            });
        }

        [Test]
        public void FreshMealsFromElleGiantThroughMorphSurviveReloads()
        {
            CheckMeals(new[] {
                ("ElleGiant", 41), ("Enchantress", 8), ("FrostBat", 7), ("GasBall", 2),
                ("GiantSquid", 83), ("Gibberer", 14), ("Gnome", 13), ("Hatchetfish", 2),
                ("HillGiant", 83), ("Homunculus", 2), ("Hrygar", 6), ("Imp", 1),
                ("Iridorn", 3), ("Jacchus", 8), ("Kalvin", 2), ("KnellBird", 2),
                ("Kobold", 8), ("Lacunar", 11), ("Lorkesth", 27), ("Migdnart", 26),
                ("Moleman", 11), ("Morph", 11)
            });
        }

        [Test]
        public void FreshMealsFromMudmanThroughZardonRetainNutritionAcrossReloads()
        {
            CheckMeals(new[] {
                ("Mudman", 13), ("Nidslacr", 85), ("Ogre", 24), ("Orc", 19),
                ("PaleMoss", 1), ("Pelgrat", 11), ("PyrtaAth", 2), ("Qivuit", 11),
                ("Ramapith", 8), ("Rat", 3), ("Raven", 3), ("RockGiant", 29),
                ("Ruxicon", 0), ("Secitt", 6), ("Sentinel", 2), ("ShadowDog", 6),
                ("StunJelly", 13), ("Troll", 28), ("Ull", 41), ("Vanisher", 6),
                ("Werewolf", 13), ("Wier", 11), ("WildBoar", 41), ("WildDog", 6),
                ("WoodDwarf", 19), ("Wyvern", 85), ("Xyxort", 41), ("Yapok", 15),
                ("Yeti", 24), ("Zardon", 10)
            });
        }

        private static void CheckMeals((string Sign, int Nutrition)[] meals)
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            using var game = TravelTests.Load();
            game.Player.Satiety = 500;
            int food = game.Player.Satiety, turn = game.Player.Turn;
            int hp = game.Player.HPCur, morality = game.Player.Morality;

            foreach (var (sign, nutrition) in meals) {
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
