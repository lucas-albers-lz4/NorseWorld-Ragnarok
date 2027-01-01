using NUnit.Framework;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using static NWR.Tests.Guide.DeadlyMealTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class MoralityMealTests
    {
        [Test]
        public void RepeatedHumanMealsInNiflheimCannotWrapMoralityToPositive()
        {
            using var seed = new SeededEngine(58);
            using var game = Start();
            var hero = game.Player;
            hero.Morality = -75;
            hero.SetAbility(AbilityID.Resist_Cold, 1);
            // Isolate the penalty from enemy attacks. Let the first meal trigger exile.
            game.GetField(GlobalVars.Layer_Niflheim, 1, 1).Creatures.Clear();
            Assert.AreEqual(GlobalVars.Layer_Midgard, hero.LayerID);
            foreach (int expected in new[] { -100, -125, sbyte.MinValue, sbyte.MinValue }) {
                int turn = hero.Turn, food = hero.Satiety;
                Eat(game, "Norseman", 11);
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.AreEqual(food + 10, hero.Satiety);
                Assert.AreEqual(GlobalVars.Layer_Niflheim, hero.LayerID);
                Assert.AreEqual(expected, hero.Morality);

                game.SaveGame(9);
                game.LoadGame(9);
                hero = game.Player;
                Assert.AreEqual(GlobalVars.Layer_Niflheim, hero.LayerID);
                Assert.AreEqual(expected, hero.Morality);
                Assert.IsNull(hero.FindItem("DeadBody"));
            }
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
