using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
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
    public class WraithMealTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        private sealed class MealRoll(int width, int roll) : Random(58)
        {
            public override int Next(int maxValue) => maxValue == width ? roll : base.Next(maxValue);
        }

        // Stage the foe in a clear room. Leave HP, death, corpse generation,
        // pickup and consumption to the engine.
        private static NWGameSpace Hunt(string sign)
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            var game = TravelTests.Load();
            var field = DisruptionHornTests.Chamber(game);
            var hero = game.Player;
            hero.Satiety = 1000;
            var foe = field.AddCreature(8, 8, game.FindDataEntry(sign).GUID);
            if (sign == "AirGhola") {
                Assert.AreEqual(CreatureState.Undead, foe.State);
                var wand = TestWorld.SpawnItem(hero, "Wand_Deanimation", 1, true);
                wand.State = ItemState.is_Normal;
                wand.Bonus = 2;
                var host = (TestHost)GlobalVars.nwrHost;
                int turn = hero.Turn;
                game.DoPlayerAction(CreatureAction.caItemUse, wand.UID);
                Assert.AreSame(wand, host.PendingTarget.Source);
                host.AnswerDirection(Directions.DtNorth);
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.AreEqual(1, wand.Bonus);
            } else {
                hero.ToHit = 100;
                Act(game, CreatureAction.caAttackMelee, Directions.DtNorth);
            }
            Assert.AreEqual(CreatureState.Dead, foe.State);
            var meal = (Item)field.FindItem(8, 8);
            Assert.AreEqual(GlobalVars.iid_DeadBody, meal.CLSID);
            Assert.AreSame(foe, meal.Contents[0]);
            Act(game, CreatureAction.caMove, Directions.DtNorth);
            Act(game, CreatureAction.caItemPickup, meal.UID);
            Assert.AreSame(meal, hero.FindItem("DeadBody"));
            Assert.AreEqual(ItemState.is_Normal, meal.State);
            Console.WriteLine($"{sign} T{hero.Turn} {meal.Name}, satiety {meal.Satiety}");
            game.SaveGame(Slot);
            return game;
        }

        private static void Eat(NWGameSpace game, string sign, int food, Random roll)
        {
            game.LoadGame(Slot);
            var hero = game.Player;
            var meal = hero.FindItem("DeadBody");
            Assert.AreEqual(sign, ((NWCreature)meal.Contents[0]).Entry.Sign);
            Assert.AreEqual(food, meal.Satiety);
            int before = hero.Satiety;
            ((TestHost)GlobalVars.nwrHost).Messages.Clear();
            using (new SeededEngine(roll))
                game.DoPlayerAction(CreatureAction.caItemUse, meal.UID);
            Assert.AreEqual(before + food, hero.Satiety);
            Assert.IsNull(hero.FindItem("DeadBody"));
        }

        [Test]
        public void DeanimatedAirGholaLowersStrengthOnlyBelowThirty()
        {
            using var seed = new SeededEngine(58);
            using var game = Hunt("AirGhola");
            int strength = game.Player.Strength, turn = game.Player.Turn;
            foreach (int roll in new[] { 29, 30 }) {
                Eat(game, "AirGhola", 2, new MealRoll(101, roll));
                bool weaker = roll < 30;
                var messages = ((TestHost)GlobalVars.nwrHost).Messages;
                Assert.AreEqual(weaker, messages.Contains(BaseLocale.GetStr(RS.rs_YouFeelsAWeakness)));
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, game.Player.Turn);
                Assert.AreEqual(strength - (weaker ? 1 : 0), game.Player.Strength);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void BrownBatConfusionExpiresNaturallyAfterReloadAtBothEndpoints()
        {
            using var seed = new SeededEngine(58);
            using var game = Hunt("BrownBat");
            int turn = game.Player.Turn;
            foreach (int duration in new[] { 5, 15 }) {
                Eat(game, "BrownBat", 3, new MealRoll(11, duration - 5));
                Assert.AreEqual(duration, game.Player.Effects.FindEffectByID(EffectID.eid_Confusion).Duration);
                game.ProcessGameStep();
                game.SaveGame(10);
                game.LoadGame(10);
                var hero = game.Player;
                for (int left = duration - 1; left > 0; left--) {
                    Assert.IsTrue(hero.Confused);
                    Assert.AreEqual(left, hero.Effects.FindEffectByID(EffectID.eid_Confusion).Duration);
                    Act(game, CreatureAction.caWait, 0);
                }
                Assert.IsFalse(hero.Confused);
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Confusion));
                Assert.AreEqual(turn + duration, hero.Turn);
                Assert.IsNull(hero.FindItem("DeadBody"));
                Console.WriteLine($"Brown bat confusion {duration} turns, ended T{hero.Turn}");
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
