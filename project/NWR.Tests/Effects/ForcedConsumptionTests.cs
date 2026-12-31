using System;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

namespace NWR.Tests.Effects
{
    [TestFixture]
    public class ForcedConsumptionTests
    {
        private static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            return TravelTests.Load();
        }

        private static int ReadCursedScroll(NWGameSpace game)
        {
            var hero = game.Player;
            var scroll = TestWorld.SpawnItem(hero, "Scroll_TimeStop", 2, true);
            scroll.State = ItemState.is_Cursed;
            game.DoPlayerAction(CreatureAction.caItemUse, scroll.UID);
            Assert.AreEqual(1, hero.FindItem("Scroll_TimeStop").Count);
            Assert.IsFalse(game.TimeStop);
            Assert.AreEqual(TurnState.Skip, game.TurnState);
            int duration = hero.Effects.FindEffectByID(EffectID.eid_HurtleThroughTime).Duration;
            Assert.GreaterOrEqual(duration, 10);
            Assert.LessOrEqual(duration, 30);
            return duration;
        }

        [Test]
        public void CursedTimeStop_OverlappingHungerSwoonAndReloadSpendOneScroll()
        {
            using (new SeededEngine(73))
            using (var game = Start()) {
                var hero = game.Player;
                hero.Satiety = 151;
                int hurtle = ReadCursedScroll(game);
                game.ProcessGameStep(delayForcedTurn: false);
                int swoon = hero.Effects.FindEffectByID(EffectID.eid_Swoon).Duration;
                Assert.Greater(swoon + 1, hurtle, "Exercise Swoon lasting beyond Hurtle");
                game.SaveGame(SaveLoadScenarios.TestSlot);
                game.LoadGame(SaveLoadScenarios.TestSlot);
                hero = game.Player;
                Assert.AreEqual(hurtle - 1, hero.Effects.FindEffectByID(EffectID.eid_HurtleThroughTime).Duration);
                Assert.AreEqual(swoon, hero.Effects.FindEffectByID(EffectID.eid_Swoon).Duration);
                for (int i = 1; i <= swoon; i++) {
                    Assert.AreEqual(TurnState.Skip, game.TurnState);
                    game.DoPlayerAction(CreatureAction.caItemUse, hero.FindItem("Scroll_TimeStop").UID);
                    game.ProcessGameStep(delayForcedTurn: false);
                    Assert.AreEqual(i + 1, hero.Turn);
                    Assert.AreEqual(150 - i, hero.Satiety);
                    Assert.AreEqual(1, hero.FindItem("Scroll_TimeStop").Count);
                }
                Assert.AreEqual(TurnState.Done, game.TurnState);
                game.ProcessGameStep(delayForcedTurn: false);
                FieldPlay.RequireControl(game);
                Assert.AreEqual(swoon + 2, hero.Turn);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void SpeckledGrowth_CannotWalkDuringHungerSwoon()
        {
            CheckInsanity(EffectID.eid_Swoon);
        }

        [Test]
        public void SpeckledGrowth_CannotWalkDuringCursedTimeStop()
        {
            CheckInsanity(EffectID.eid_HurtleThroughTime);
        }

        private static void CheckInsanity(EffectID forced)
        {
            using (new SeededEngine(73))
            using (var game = Start()) {
                var hero = game.Player;
                var origin = hero.Location;
                hero.Satiety = (short)(forced == EffectID.eid_Swoon ? 150 : 500);
                var food = TestWorld.SpawnItem(hero, "SpeckledGrowth", 2, true);
                food.State = ItemState.is_Normal;
                game.DoPlayerAction(CreatureAction.caItemUse, food.UID);
                using (new SeededEngine(1)) game.ProcessGameStep(delayForcedTurn: false);
                if (forced == EffectID.eid_HurtleThroughTime) {
                    ReadCursedScroll(game);
                    using (new SeededEngine(1)) game.ProcessGameStep(delayForcedTurn: false);
                }

                // Trigger the meal's Insanity roll while the reader is immobilized.
                int left = hero.Effects.FindEffectByID(forced).Duration;
                int turn = hero.Turn, satiety = hero.Satiety;
                using (new SeededEngine(14)) game.ProcessGameStep(delayForcedTurn: false);
                Assert.IsTrue(hero.Prowling);
                Assert.AreEqual(origin, hero.Location, forced.ToString());
                Assert.IsFalse(hero.HasTurn());
                Assert.AreEqual(left - 1, hero.Effects.FindEffectByID(forced).Duration);
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.AreEqual(satiety - 1, hero.Satiety);

                // Shorten only the prowl. Let the restored timed effect expire naturally.
                hero.Effects.FindEffectByID(EffectID.eid_Prowling).Duration = 3;
                for (int i = 0; i < 40 && game.TurnState != TurnState.Wait; i++) {
                    using (new SeededEngine(1)) game.ProcessGameStep(delayForcedTurn: false);
                    Assert.AreEqual(origin, hero.Location);
                }
                FieldPlay.RequireControl(game);
                Assert.IsFalse(hero.Prowling);
                Assert.IsNull(hero.Effects.FindEffectByID(forced));
                Assert.AreEqual(1, hero.FindItem("SpeckledGrowth").Count);
                if (forced == EffectID.eid_HurtleThroughTime)
                    Assert.AreEqual(1, hero.FindItem("Scroll_TimeStop").Count);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
