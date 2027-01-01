using System;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class NetThrowTests
    {
        private sealed class Roll(bool miss) : Random(43)
        {
            public override int Next(int maxValue) => maxValue == 101 ? (miss ? 100 : 0) : base.Next(maxValue);
        }

        [Test]
        public void ContactHoldsEvenOnAPhysicalMissAndExpiresAfterReload()
        {
            using var seed = new SeededEngine(59);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            foreach (bool miss in new[] { false, true }) {
                using var game = TravelTests.Load();
                var hero = game.Player;
                hero.DropAll();
                var field = game.GetField(GlobalVars.Layer_Midgard, 1, 1);
                TestWorld.ClearCreatures(field);
                for (int x = 5; x <= 9; x++) {
                    var tile = field.GetTile(x, 8);
                    tile.Background = PlaceID.pid_Floor;
                    tile.Foreground = (ushort)PlaceID.pid_Undefined;
                }
                hero.TransferTo(GlobalVars.Layer_Midgard, 1, 1, 5, 8, StaticData.MapArea, true, false);
                var net = TestWorld.SpawnItem(hero, "Net", 1, true);
                net.State = ItemState.is_Normal;
                Act(game, CreatureAction.caItemWear, net.UID);
                var rat = game.AddCreatureEx(hero.LayerID, 1, 1, 9, 8, game.FindDataEntry("Rat").GUID);
                rat.ArmorClass = 0;
                rat.HPMax = rat.HPCur = 200;
                int turn = hero.Turn;
                int bonus = (int)Math.Round(hero.Strength / 14.0 + hero.Luck / 40.0 + hero.Level / 6.0);
                Assert.Greater(bonus, 0);
                using (new SeededEngine(new Roll(miss)))
                    game.DoPlayerAction(CreatureAction.caAttackShoot, Directions.DtEast);
                Assert.AreEqual(miss ? 0 : bonus, 200 - rat.HPCur);
                Assert.IsFalse(rat.HasTurn());
                int duration = rat.Effects.FindEffectByID(EffectID.eid_CaughtInNet).Duration;
                Assert.That(duration, Is.InRange(15, 25));
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.IsNull(hero.FindItem("Net"));
                game.SaveGame(9);
                game.LoadGame(9);
                rat = (NWR.Creatures.NWCreature)game.Player.CurrentField.FindCreature(9, 8);
                Assert.IsNotNull(rat);
                int remaining = rat.Effects.FindEffectByID(EffectID.eid_CaughtInNet).Duration;
                Console.WriteLine($"Net {duration} -> {remaining}, miss {miss}");
                Assert.AreEqual(duration - 1, remaining);
                for (int i = 0; i < remaining; i++) {
                    Assert.IsFalse(rat.HasTurn());
                    Act(game, CreatureAction.caWait, 0);
                }
                Assert.IsTrue(rat.HasTurn());
                Assert.IsNull(rat.Effects.FindEffectByID(EffectID.eid_CaughtInNet));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
