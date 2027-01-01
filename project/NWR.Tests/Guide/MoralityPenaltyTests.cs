using System;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class MoralityPenaltyTests
    {
        // Force outcome six of the seven possible Pure Evil effects.
        private sealed class BlindRoll() : Random(58)
        {
            public override int Next(int maxValue) => maxValue == 7 ? 5 : base.Next(maxValue);
        }

        [Test]
        public void PureEvilBlindnessSaturatesMoralityAtTheSignedMinimum()
        {
            using var seed = new SeededEngine(58);
            foreach (int start in new[] { 0, -113, -114, -128 }) {
                using var game = DeadlyMealTests.Start();
                var hero = game.Player;
                hero.Morality = (sbyte)start;
                var scroll = TestWorld.SpawnItem(hero, "Scroll_PureEvil", 1, true);
                scroll.State = ItemState.is_Normal;
                int turn = hero.Turn;
                using (new SeededEngine(new BlindRoll()))
                    game.DoPlayerAction(CreatureAction.caItemUse, scroll.UID);
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.IsNull(hero.FindItem("Scroll_PureEvil"));
                Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Blindness));
                int expected = Math.Max(sbyte.MinValue, start - 15);
                Assert.AreEqual(expected, hero.Morality, $"Pure Evil from {start}");
                game.SaveGame(9);
                game.LoadGame(9);
                Assert.AreEqual(expected, game.Player.Morality);
                Assert.IsNotNull(game.Player.Effects.FindEffectByID(EffectID.eid_Blindness));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
