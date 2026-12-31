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
    public class ForcedDeathTests
    {
        [Test]
        public void PoisonBeforeInsanityExpiry_EndsForcedTurnsAndCreatesOneGhost()
        {
            foreach (bool forced in new[] { false, true })
            using (new SeededEngine(58)) {
                const int slot = SaveLoadScenarios.TestSlot;
                SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", slot);
                using var game = TravelTests.Load();
                var hero = game.Player;
                var host = (TestHost)GlobalVars.nwrHost;
                int deaths = 0;
                // Mirror the desktop death callback in a ghost-eligible forest.
                host.OnPlayerDeath = () => {
                    deaths++;
                    var ghost = hero.CreateGhost();
                    if (ghost != null) host.GhostsList.Add(ghost);
                };
                var forest = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
                var start = forest.SearchFreeLocation();
                hero.TransferTo(GlobalVars.Layer_Midgard, 4, 4, start.X, start.Y, StaticData.MapArea, true, false);
                hero.HPCur = 1;
                hero.AddEffect(EffectID.eid_Poisoned, ItemState.is_Normal, EffectAction.ea_EachTurn, 1, "");
                if (forced) {
                    hero.UseEffect(EffectID.eid_Insanity, null, InvokeMode.im_ItSelf, null);
                    hero.Effects.FindEffectByID(EffectID.eid_Prowling).Duration = 3;
                    Assert.AreEqual(TurnState.Skip, game.TurnState);
                } else {
                    game.DoPlayerAction(CreatureAction.caWait, 0);
                }
                game.ProcessGameStep();
                CollectionAssert.Contains(host.Messages, BaseLocale.GetStr(RS.rs_VenomReachesYourHeart));
                int deathTurn = hero.Turn;
                void RequireTerminal()
                {
                    Assert.AreEqual(CreatureState.Dead, hero.State);
                    Assert.AreEqual(TurnState.Wait, game.TurnState);
                    Assert.AreEqual(deathTurn, hero.Turn);
                    Assert.AreEqual(1, hero.HPCur, "No recovery after death");
                    Assert.AreEqual(start, hero.Location);
                    Assert.AreNotSame(hero, hero.CurrentField.FindCreature(start.X, start.Y));
                    Assert.IsFalse(hero.Prowling);
                    Assert.IsNull(hero.ProwlImage);
                    Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Prowling));
                    Assert.AreEqual(1, deaths);
                    Assert.AreEqual(1, host.GhostsList.GhostCount);
                }
                RequireTerminal();
                game.SaveGame(9);
                for (int frame = 0; frame < 4; frame++) game.ProcessGameStep();
                RequireTerminal();
                game.LoadGame(9);
                hero = game.Player;
                RequireTerminal();
                game.DoPlayerAction(CreatureAction.caWait, 0);
                game.ProcessGameStep();
                RequireTerminal();
                game.LoadGame(slot);
                FieldPlay.RequireControl(game);
                Assert.AreEqual(0, game.Player.Turn);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
