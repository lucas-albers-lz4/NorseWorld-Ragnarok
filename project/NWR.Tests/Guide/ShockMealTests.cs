using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using static NWR.Tests.Guide.DeadlyMealTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class ShockMealTests
    {
        private sealed class MealRoll(int width, bool high) : Random(58)
        {
            public override int Next(int maxValue) =>
                maxValue == width ? (high ? width - 1 : 0) : base.Next(maxValue);
        }

        private static void Check(string sign, int nutrition, int width, bool high, int change,
            AbilityID defense = AbilityID.Ab_None, int hp = 60)
        {
            using var game = Start();
            var hero = game.Player;
            hero.HPMax = 100;
            hero.HPCur = hp;
            if (defense != AbilityID.Ab_None) hero.SetAbility(defense, 1);
            var meal = TestWorld.SpawnItem(hero, "DeadBody", 1, true);
            var body = new NWCreature(game, null);
            body.InitEx(game.FindDataEntry(sign).GUID, true, false);
            body.State = CreatureState.Dead;
            body.Turn = -10;
            meal.Contents.Add(body);
            Assert.AreEqual(nutrition, meal.Satiety);
            int food = hero.Satiety;
            using (new SeededEngine(new MealRoll(width, high)))
                game.DoPlayerAction(CreatureAction.caItemUse, meal.UID);
            Assert.AreEqual(food + nutrition, hero.Satiety);
            Assert.IsNull(hero.FindItem("DeadBody"));
            Assert.AreEqual(-1, hero.CurrentField.Items.IndexOf(meal));
            bool lethal = hp + change <= 0;
            if (!lethal) Assert.AreEqual(hp + change, hero.HPCur, sign);
            if (lethal) {
                Reload(game, CreatureState.Dead);
            } else {
                int turn = hero.Turn;
                game.ProcessGameStep();
                int recovered = hero.HPCur; // Normal regeneration runs before saving.
                game.SaveGame(9);
                game.LoadGame(9);
                Assert.AreEqual(turn + 1, game.Player.Turn);
                Assert.AreEqual(recovered, game.Player.HPCur);
                Assert.AreEqual(food + nutrition - 1, game.Player.Satiety);
                Assert.IsNull(game.Player.FindItem("DeadBody"));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void StunWormShockHealsOnlyWithRayAbsorption()
        {
            using var seed = new SeededEngine(58);
            Check("StunWorm", 3, 10, false, -11);
            Check("StunWorm", 3, 10, true, -20);
            Check("StunWorm", 3, 10, true, -20, AbilityID.Resist_Ray);
            Check("StunWorm", 3, 10, true, -20, AbilityID.Resist_Acid);
            Check("StunWorm", 3, 10, true, 20, AbilityID.Ab_RayAbsorb);
            Check("StunWorm", 3, 10, true, -20, hp: 20);
        }

        [Test]
        public void SandiffBurnsUnlessAcidResistant()
        {
            using var seed = new SeededEngine(58);
            Check("Sandiff", 2, 46, false, 0);
            Check("Sandiff", 2, 46, true, -45);
            Check("Sandiff", 2, 46, true, -45, AbilityID.Ab_RayAbsorb);
            Check("Sandiff", 2, 46, true, 0, AbilityID.Resist_Acid);
            Check("Sandiff", 2, 46, true, -45, hp: 45);
        }
    }
}
