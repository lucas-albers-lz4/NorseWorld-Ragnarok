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
    public class StalkerMealTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        // Stalker currently uses the normal Confusion and Invisibility ranges.
        private sealed class MealRoll(bool high) : Random(58)
        {
            public override int Next(int maxValue) =>
                maxValue is 11 or 101 ? (high ? maxValue - 1 : 0) : base.Next(maxValue);
        }

        [Test]
        public void StalkerConfusionEndsBeforeTheGiantCanSeeTheHeroAgain()
        {
            using var seed = new SeededEngine(58);
            foreach (bool high in new[] { false, true }) {
                SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
                using var game = TravelTests.Load();
                DisruptionHornTests.Chamber(game);
                var hero = game.Player;
                hero.Satiety = 1000;
                var meal = TestWorld.SpawnItem(hero, "DeadBody", 1, true);
                meal.State = ItemState.is_Normal;
                var corpse = new NWCreature(game, null);
                corpse.InitEx(game.FindDataEntry("Stalker").GUID, true, false);
                corpse.State = CreatureState.Dead;
                corpse.Turn = -10;
                meal.Contents.Add(corpse);
                Assert.AreEqual(3, meal.Satiety);
                int turn = hero.Turn;
                using (new SeededEngine(new MealRoll(high)))
                    game.DoPlayerAction(CreatureAction.caItemUse, meal.UID);
                Assert.AreEqual(1003, hero.Satiety);
                int confused = high ? 15 : 5;
                int hidden = high ? 210 : 110;
                Assert.AreEqual(confused, hero.Effects.FindEffectByID(EffectID.eid_Confusion).Duration);
                Assert.AreEqual(hidden, hero.Effects.FindEffectByID(EffectID.eid_Invisibility).Duration);
                game.ProcessGameStep();
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                hero = game.Player;
                Assert.IsNull(hero.FindItem("DeadBody"));

                // A detached observer evaluates sight without taking combat turns.
                using var giant = new NWCreature(game, null);
                giant.InitEx(game.FindDataEntry("HillGiant").GUID, true, false);
                for (int elapsed = 1; elapsed < hidden; elapsed++) {
                    Assert.AreEqual(elapsed < confused, hero.Confused);
                    Assert.AreEqual(hidden - elapsed, hero.Effects.FindEffectByID(EffectID.eid_Invisibility).Duration);
                    Assert.IsFalse(giant.CheckVisible(hero));
                    Act(game, CreatureAction.caWait, 0);
                }
                Assert.AreEqual(turn + hidden, hero.Turn);
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Confusion));
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Invisibility));
                Assert.IsTrue(giant.CheckVisible(hero));
                Console.WriteLine($"Stalker confusion {confused}, invisibility {hidden}, visible T{hero.Turn}");
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
