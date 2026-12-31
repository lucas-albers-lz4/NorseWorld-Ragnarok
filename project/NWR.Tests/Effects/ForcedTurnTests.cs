using System;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Effects
{
    [TestFixture]
    public class ForcedTurnTests
    {
        private static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            return TravelTests.Load();
        }

        private static void BeginInsanity(Player hero)
        {
            hero.UseEffect(EffectID.eid_Insanity, null, InvokeMode.im_ItSelf, null);
            hero.Effects.FindEffectByID(EffectID.eid_Prowling).Duration = 3;
            Assert.IsTrue(hero.Prowling);
        }

        [Test]
        public void SavedSleepAndParalysis_FinishWakeupBeforeFirstCommand()
        {
            using (new SeededEngine(58))
            using (var game = Start()) {
                var hero = game.Player;
                hero.AddEffect(EffectID.eid_Sleep, ItemState.is_Normal, EffectAction.ea_Persistent, 1, "");
                hero.AddEffect(EffectID.eid_Paralysis, ItemState.is_Normal, EffectAction.ea_Persistent, 2, "");
                game.TurnState = TurnState.Skip;
                game.SaveGame(9);
                game.LoadGame(9);
                hero = game.Player;
                Assert.AreEqual(0, hero.Turn);
                Assert.AreEqual(TurnState.Skip, game.TurnState);

                game.ProcessGameStep();
                Assert.AreEqual(1, hero.Turn);
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Sleep));
                Assert.AreEqual(1, hero.Effects.FindEffectByID(EffectID.eid_Paralysis).Duration);
                Assert.AreEqual(TurnState.Skip, game.TurnState);
                Assert.IsFalse(hero.HasTurn());

                // Relaunch during the remaining paralysis, after Sleep has expired.
                game.SaveGame(9);
                game.LoadGame(9);
                hero = game.Player;
                Assert.AreEqual(1, hero.Turn);
                Assert.AreEqual(TurnState.Skip, game.TurnState);
                game.ProcessGameStep();
                Assert.AreEqual(2, hero.Turn);
                Assert.IsTrue(hero.HasTurn());
                Assert.AreEqual(TurnState.Done, game.TurnState);

                // Desktop commits the pending turn before dispatching another key.
                game.ProcessGameStep();
                FieldPlay.RequireControl(game);
                Assert.AreEqual(3, hero.Turn);
                game.ProcessGameStep();
                Assert.AreEqual(3, hero.Turn, "No additional idle turn");
                game.DoPlayerAction(CreatureAction.caMove, Directions.DtWest);
                game.ProcessGameStep();
                FieldPlay.RequireControl(game);
                Assert.AreEqual(32, hero.PosX);
                Assert.AreEqual(4, hero.Turn);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void MovementDuringSkip_CannotOverrideSleepParalysisOrInsanity()
        {
            foreach (var id in new[] { EffectID.eid_Sleep, EffectID.eid_Paralysis, EffectID.eid_Insanity })
            using (new SeededEngine(58))
            using (var game = Start()) {
                if (id == EffectID.eid_Insanity) {
                    BeginInsanity(game.Player);
                } else {
                    game.Player.AddEffect(id, ItemState.is_Normal, EffectAction.ea_Persistent, 2, "");
                    game.TurnState = TurnState.Skip;
                    game.SaveGame(9);
                    game.LoadGame(9);
                }
                var hero = game.Player;
                Assert.AreEqual(TurnState.Skip, game.TurnState);
                var start = hero.Location;
                game.DoPlayerAction(CreatureAction.caMove, Directions.DtWest);
                Assert.AreEqual(start, hero.Location, id.ToString());
                Assert.AreEqual(0, hero.Turn);
                Assert.AreEqual(TurnState.Skip, game.TurnState);
            }
        }

        [Test]
        public void SleepDuringInsanity_DoesNotReturnControlWithProwlingStillActive()
        {
            using (new SeededEngine(58))
            using (var game = Start()) {
                var hero = game.Player;
                BeginInsanity(hero);
                hero.AddEffect(EffectID.eid_Sleep, ItemState.is_Normal, EffectAction.ea_Persistent, 1, "");
                for (int i = 1; i <= 2; i++) {
                    game.ProcessGameStep(delayForcedTurn: false);
                    Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Sleep));
                    Assert.IsTrue(hero.Prowling);
                    Assert.AreEqual(3 - i, hero.Effects.FindEffectByID(EffectID.eid_Prowling).Duration);
                    Assert.AreEqual(TurnState.Skip, game.TurnState);
                }
                game.ProcessGameStep(delayForcedTurn: false);
                Assert.IsFalse(hero.Prowling);
                Assert.AreEqual(TurnState.Done, game.TurnState);
                game.ProcessGameStep(delayForcedTurn: false);
                FieldPlay.RequireControl(game);
                game.SaveGame(9);
                game.LoadGame(9);
                FieldPlay.RequireControl(game);
                Assert.IsFalse(game.Player.Prowling);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void ParalysisBeforeInsanity_StaysForcedThroughSnapshotRestoration()
        {
            using (new SeededEngine(58))
            using (var game = Start()) {
                var hero = game.Player;
                hero.AddEffect(EffectID.eid_Paralysis, ItemState.is_Normal, EffectAction.ea_Persistent, 2, "");
                BeginInsanity(hero);
                for (int i = 0; i < 3; i++) {
                    Assert.AreEqual(TurnState.Skip, game.TurnState);
                    game.ProcessGameStep(delayForcedTurn: false);
                }
                // The restored body still has its original timed effect. Never
                // expose manual control between the two automatic intervals.
                Assert.IsFalse(hero.Prowling);
                Assert.IsFalse(hero.HasTurn());
                Assert.AreEqual(TurnState.Skip, game.TurnState);
                game.ProcessGameStep(delayForcedTurn: false);
                Assert.AreEqual(TurnState.Skip, game.TurnState);
                game.ProcessGameStep(delayForcedTurn: false);
                Assert.AreEqual(TurnState.Done, game.TurnState);
                game.ProcessGameStep(delayForcedTurn: false);
                FieldPlay.RequireControl(game);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
