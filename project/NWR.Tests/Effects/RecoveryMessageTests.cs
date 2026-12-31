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
    public class RecoveryMessageTests
    {
        private static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            return TravelTests.Load();
        }

        private static void Disable(NWGameSpace game, EffectID id, int ticks)
        {
            game.Player.AddEffect(id, ItemState.is_Normal, EffectAction.ea_Persistent, ticks, "");
            game.TurnState = TurnState.Skip;
        }

        private static int Messages(int id)
        {
            string text = BaseLocale.GetStr(id);
            return ((TestHost)GlobalVars.nwrHost).Messages.FindAll(m => m == text).Count;
        }

        private static void CheckOverlap(bool together)
        {
            using (new SeededEngine(74))
            using (var game = Start()) {
                Disable(game, EffectID.eid_Sleep, together ? 1 : 4);
                Disable(game, EffectID.eid_Paralysis, together ? 1 : 3);
                Disable(game, EffectID.eid_Swoon, together ? 1 : 2);
                Disable(game, EffectID.eid_HurtleThroughTime, 1);
                int last = together ? 1 : 4;
                for (int tick = 1; tick <= last; tick++) {
                    game.ProcessGameStep(delayForcedTurn: false);
                    Assert.AreEqual(tick, game.Player.Turn);
                    Assert.AreEqual(tick == last ? TurnState.Done : TurnState.Skip, game.TurnState);
                    Assert.AreEqual(1, Messages(RS.rs_YouStepIntoFlowOfTime), "Hurtle ends on the first tick");
                    Assert.AreEqual(0, Messages(RS.rs_YouCanMoveAgain), "No input yet at tick " + tick);
                }
                game.ProcessGameStep(delayForcedTurn: false);
                FieldPlay.RequireControl(game);
                Assert.AreEqual(last + 1, game.Player.Turn);
                Assert.AreEqual(1, Messages(RS.rs_YouCanMoveAgain));
                game.ProcessGameStep(delayForcedTurn: false);
                game.DoPlayerAction(CreatureAction.caWait, 0);
                game.ProcessGameStep(delayForcedTurn: false);
                Assert.AreEqual(last + 2, game.Player.Turn);
                Assert.AreEqual(1, Messages(RS.rs_YouCanMoveAgain), "No repeat on idle or manual turns");
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void SimultaneousExpiry_AnnouncesOnceAfterWakeup()
        {
            CheckOverlap(true);
        }

        [Test]
        public void StaggeredExpiry_AnnouncesOnceAfterWakeup()
        {
            CheckOverlap(false);
        }

        [Test]
        public void HungerOnWakeup_PostponesMovementUntilSwoonEnds()
        {
            using (new SeededEngine(74))
            using (var game = Start()) {
                var hero = game.Player;
                hero.Satiety = 152;
                Disable(game, EffectID.eid_Sleep, 1);
                game.ProcessGameStep(delayForcedTurn: false);
                Assert.AreEqual(TurnState.Done, game.TurnState);
                game.ProcessGameStep(delayForcedTurn: false);
                Assert.AreEqual(150, hero.Satiety);
                Assert.AreEqual(TurnState.Skip, game.TurnState);
                int duration = hero.Effects.FindEffectByID(EffectID.eid_Swoon).Duration;
                for (int i = 0; i < duration; i++) {
                    Assert.AreEqual(0, Messages(RS.rs_YouCanMoveAgain));
                    game.ProcessGameStep(delayForcedTurn: false);
                }
                Assert.AreEqual(TurnState.Done, game.TurnState);
                Assert.AreEqual(0, Messages(RS.rs_YouCanMoveAgain));
                game.ProcessGameStep(delayForcedTurn: false);
                FieldPlay.RequireControl(game);
                Assert.AreEqual(duration + 3, hero.Turn);
                Assert.AreEqual(1, Messages(RS.rs_YouCanMoveAgain));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void PoisonOnExpiryOrWakeup_NeverAnnouncesMovement()
        {
            foreach (bool onWakeup in new[] { false, true })
            using (new SeededEngine(74))
            using (var game = Start()) {
                void Poison() => game.Player.AddEffect(EffectID.eid_Poisoned, ItemState.is_Normal, EffectAction.ea_EachTurn, 1, "");
                // Effects run newest first, so paralysis expires before lethal poison.
                if (!onWakeup) Poison();
                Disable(game, EffectID.eid_Paralysis, 1);
                if (onWakeup) {
                    game.ProcessGameStep(delayForcedTurn: false);
                    Assert.AreEqual(TurnState.Done, game.TurnState);
                    Poison();
                }
                game.ProcessGameStep(delayForcedTurn: false);
                Assert.AreEqual(CreatureState.Dead, game.Player.State);
                Assert.AreEqual(TurnState.Wait, game.TurnState);
                Assert.AreEqual(1, Messages(RS.rs_VenomReachesYourHeart));
                game.ProcessGameStep(delayForcedTurn: false);
                Assert.AreEqual(0, Messages(RS.rs_YouCanMoveAgain), "Poison on wakeup " + onWakeup);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
