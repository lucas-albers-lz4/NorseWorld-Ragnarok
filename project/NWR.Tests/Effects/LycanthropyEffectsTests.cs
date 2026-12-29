using System;
using System.IO;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

namespace NWR.Tests.Effects
{
    [TestFixture]
    public class LycanthropyEffectsTests
    {
        [Test]
        public void Lycanthropy_ReplacingEffectsDuringTick_StopsOldList()
        {
            string root = AppDomain.CurrentDomain.BaseDirectory;
            NWGameSpace game = HarnessBootstrap.Init(root);
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            Player player = game.Player;
            EffectsList effects = player.Effects;

            // Force the usual random trigger, with two earlier entries still awaiting a tick.
            effects.Add(new Effect(game, player, EffectID.eid_Blindness, null, EffectAction.ea_Persistent, 5, 1));
            effects.Add(new Effect(game, player, EffectID.eid_Blessing, null, EffectAction.ea_Persistent, 5, 1));
            var trigger = new Effect(game, player, EffectID.eid_Lycanthropy, null, EffectAction.ea_EachTurn, 5, 1);
            effects.Add(trigger);
            effects.Execute();

            Assert.IsTrue(player.Prowling);
            Assert.AreEqual(1, effects.Count);
            Effect prowling = effects.FindEffectByID(EffectID.eid_Prowling);
            Assert.IsNotNull(prowling);
            // Execute catches and logs invalid indexes, so an exception assertion alone misses the bug.
            StringAssert.DoesNotContain("EffectsList.execute():", File.ReadAllText(HarnessBootstrap.LogPath));
            Assert.AreEqual(5, trigger.Duration, "The discarded effect must not keep ticking.");

            int duration = prowling.Duration;
            effects.Execute();
            Assert.AreEqual(duration - 1, prowling.Duration);
            player.ProwlingEnd();
            effects.Clear();
        }
    }
}
