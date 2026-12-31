using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Combat
{
    [TestFixture]
    public class QueuedAttackTests
    {
        [Test]
        public void GuardFindsAttackerAndConsumesTheQueuedAttackOnce()
        {
            using var seed = new SeededEngine(57);
            var root = AppDomain.CurrentDomain.BaseDirectory;
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", SaveLoadScenarios.TestSlot);
            using var game = HarnessBootstrap.Init(root);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            var host = (TestHost)GlobalVars.nwrHost;
            Assert.IsFalse(host.ForwardQueuedEvents);
            host.ForwardQueuedEvents = true;
            var hero = game.Player;
            var guard = (NWCreature)hero.CurrentField.FindCreature(hero.PosX + 1, hero.PosY);
            Assert.AreEqual("Guardsman", guard.Entry.Sign);
            hero.Alignment = Alignment.am_Neutral;
            Assert.AreEqual(Reaction.Neutral, guard.GetReaction(hero));
            // Observe the event before the NPC turn can consume it.
            game.DoPlayerAction(CreatureAction.caAttackMelee, Directions.DtEast);
            Assert.AreEqual(CreatureState.Alive, guard.State);
            var attack = game.PeekEvent(guard, EventID.event_Attack, false);
            Assert.IsNotNull(attack);
            Assert.AreSame(hero, attack.Sender);
            Assert.AreSame(guard, attack.Receiver);
            Assert.AreSame(hero, guard.FindEnemy());
            Assert.IsNull(game.PeekEvent(guard, EventID.event_Attack, false));
        }
    }
}
