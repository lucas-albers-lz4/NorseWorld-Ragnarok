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
    public class VenomCureTests
    {
        private static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            return TravelTests.Load();
        }

        private static void DrinkVenom(NWGameSpace game)
        {
            var hero = game.Player;
            var venom = TestWorld.SpawnItem(hero, "Potion_Venom", 1, true);
            venom.State = ItemState.is_Normal;
            game.DoPlayerAction(CreatureAction.caItemUse, venom.UID);
            game.ProcessGameStep(delayForcedTurn: false);
            FieldPlay.RequireControl(game);
            Assert.IsNull(hero.FindItem("Potion_Venom"));
            var effect = hero.Effects.FindEffectByID(EffectID.eid_Poisoned);
            Assert.IsNotNull(effect);
            // Shorten the rolled duration to exercise the final two steps.
            effect.Duration = 2;
        }

        [Test]
        public void BlessedCuringOnLastAction_NeutralizesVenomBeforeFatalTick()
        {
            using (new SeededEngine(77))
            using (var game = Start()) {
                var hero = game.Player;
                var messages = ((TestHost)GlobalVars.nwrHost).Messages;
                var cure = hero.FindItem("Potion_Curing");
                Assert.IsNotNull(cure);
                cure.State = ItemState.is_Blessed;
                int doses = cure.Count;
                DrinkVenom(game);
                game.DoPlayerAction(CreatureAction.caWait, 0);
                game.ProcessGameStep(delayForcedTurn: false);
                FieldPlay.RequireControl(game);
                Assert.AreEqual(1, hero.Effects.FindEffectByID(EffectID.eid_Poisoned).Duration);
                game.DoPlayerAction(CreatureAction.caItemUse, cure.UID);
                game.ProcessGameStep(delayForcedTurn: false);
                FieldPlay.RequireControl(game);
                Assert.AreEqual(3, hero.Turn);
                Assert.AreEqual(doses - 1, hero.FindItem("Potion_Curing")?.Count ?? 0);
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Poisoned));
                CollectionAssert.Contains(messages, BaseLocale.GetStr(RS.rs_VenomIsNeutralized));
                CollectionAssert.DoesNotContain(messages, BaseLocale.GetStr(RS.rs_VenomReachesYourHeart));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void UncuredVenom_KillsOnSecondForcedTurnBeforeWaking()
        {
            using (new SeededEngine(77))
            using (var game = Start()) {
                var hero = game.Player;
                var messages = ((TestHost)GlobalVars.nwrHost).Messages;
                DrinkVenom(game);
                hero.AddEffect(EffectID.eid_Sleep, ItemState.is_Normal, EffectAction.ea_Persistent, 3, "");
                game.TurnState = TurnState.Skip;
                game.ProcessGameStep(delayForcedTurn: false);
                Assert.AreEqual(TurnState.Skip, game.TurnState);
                Assert.AreEqual(1, hero.Effects.FindEffectByID(EffectID.eid_Poisoned).Duration);
                CollectionAssert.DoesNotContain(messages, BaseLocale.GetStr(RS.rs_VenomReachesYourHeart));
                game.ProcessGameStep(delayForcedTurn: false);
                Assert.AreEqual(CreatureState.Dead, hero.State);
                Assert.AreEqual(TurnState.Wait, game.TurnState);
                CollectionAssert.Contains(messages, BaseLocale.GetStr(RS.rs_VenomReachesYourHeart));
                CollectionAssert.DoesNotContain(messages, BaseLocale.GetStr(RS.rs_YouCanMoveAgain));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
