using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;

namespace NWR.Tests.Integration.Scenarios
{
    // Run on the actual turn-zero save from the new-game SDL route. Keep the
    // branch in memory so the launcher's original checkpoint stays playable.
    internal static class StarterActions
    {
        public static void Run(string root, string hero)
        {
            using (new SeededEngine(47))
            using (var game = HarnessBootstrap.Init(root)) {
                game.LoadGame(0);
                var player = game.Player;
                Assert.AreEqual(hero, player.Entry.Sign);
                Assert.AreEqual(0, player.Turn);
                switch (hero) {
                    case "Alchemist": DrinkSpeedPotion(game); break;
                    case "Conjurer": SetRecall(player); break;
                    default: throw new ArgumentException("No starter action for " + hero);
                }
                Assert.AreEqual(CreatureState.Alive, player.State);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        private static void SetRecall(Player player)
        {
            Assert.AreEqual(5, player.MPCur);
            Assert.IsNull(player.Memory.Find("RecallPos"));
            player.UseSpell(EffectID.eid_SetRecall, null);
            Assert.AreEqual(4, player.MPCur);
            var marker = (RecallPos)player.Memory.Find("RecallPos");
            Assert.IsNotNull(marker);
            Assert.AreEqual(player.LayerID, marker.Layer);
            Assert.AreEqual(player.Field, marker.Field);
            Assert.AreEqual(player.Location, marker.Pos);
            Console.WriteLine("OK  Conjurer spent one MP and marked the starting tile");
        }

        private static void DrinkSpeedPotion(NWGameSpace game)
        {
            Player player = game.Player;
            var potion = player.FindItem("Potion_Speed");
            Assert.IsNotNull(potion);
            const EffectID id = EffectID.eid_Speedup;
            Assert.IsNull(player.Effects.FindEffectByID(id));
            int speed = player.Speed;
            player.UseItem(potion, null);
            Assert.AreEqual(-1, player.Items.IndexOf(potion));
            var effect = player.Effects.FindEffectByID(id);
            Assert.IsNotNull(effect);
            Assert.Greater(effect.Magnitude, 0);
            Assert.AreEqual(speed + effect.Magnitude, player.Speed);
            int duration = effect.Duration;
            Assert.Greater(duration, 1);
            Assert.LessOrEqual(duration, 100);
            TestWorld.RunTurns(game, duration - 1);
            Assert.AreSame(effect, player.Effects.FindEffectByID(id));
            Assert.AreEqual(1, effect.Duration);
            TestWorld.RunTurns(game, 1);
            Assert.IsNull(player.Effects.FindEffectByID(id));
            Assert.AreEqual(speed, player.Speed);
            Console.WriteLine("OK  Alchemist consumed speed potion and returned to speed {0} after {1} waits", speed, duration);
        }
    }
}
