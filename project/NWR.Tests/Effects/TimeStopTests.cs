using System;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Universe;

namespace NWR.Tests.Effects
{
    [TestFixture]
    public class TimeStopTests
    {
        private static void CheckOccupants(NWField field)
        {
            for (int i = 0; i < field.Creatures.Count; i++) {
                var actor = field.Creatures[i];
                Assert.AreSame(actor, field.FindCreature(actor.PosX, actor.PosY),
                    actor.Entry.Sign + " displaced at " + actor.Location);
            }
        }

        [Test]
        public void CrowdedGate_UsesOnlyFreeCornerWithoutDisplacingTheReader()
        {
            string root = AppDomain.CurrentDomain.BaseDirectory;
            const int slot = SaveLoadScenarios.TestSlot;
            using (new SeededEngine(58))
            using (var game = HarnessBootstrap.Init(root)) {
                SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
                game.LoadGame(slot);
                var hero = game.Player;
                var field = game.GetField(GlobalVars.Layer_Asgard, 0, 0);
                for (int y = 0; y <= 6; y++) {
                    for (int x = 0; x <= 6; x++) {
                        var tile = field.GetTile(x, y);
                        tile.Background = (ushort)(x == y && x <= 1 ? PlaceID.pid_Grass : PlaceID.pid_Rock);
                        tile.Foreground = PlaceID.pid_Undefined;
                    }
                }
                Assert.IsNull(field.FindCreature(0, 0));
                Assert.IsNull(field.FindCreature(1, 1));
                hero.TransferTo(GlobalVars.Layer_Asgard, 0, 0, 1, 1, StaticData.MapArea, true, false);
                int before = field.Creatures.Count;
                var scroll = TestWorld.SpawnItem(hero, "Scroll_TimeStop", 1, true);
                scroll.State = ItemState.is_Normal;
                game.DoPlayerAction(CreatureAction.caItemUse, scroll.UID);
                game.ProcessGameStep();
                Assert.IsTrue(game.TimeStop);
                Assert.AreSame(hero, field.FindCreature(1, 1));
                Assert.AreEqual(before + 1, field.Creatures.Count);
                Assert.IsNotNull(field.FindCreature(0, 0));
                CheckOccupants(field);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void ValhallaGate_HasDistinctOccupantsWhileTimeIsStoppedAndAfterReload()
        {
            string root = AppDomain.CurrentDomain.BaseDirectory;
            const int slot = SaveLoadScenarios.TestSlot;
            using (new SeededEngine(58)) {
                int count, duration;
                SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
                using (var game = HarnessBootstrap.Init(root)) {
                    game.LoadGame(slot);
                    var hero = game.Player;
                    hero.TransferTo(GlobalVars.Layer_Asgard, 0, 0, 36, 10, StaticData.MapArea, true, false);
                    var field = hero.CurrentField;
                    Assert.AreEqual(GlobalVars.Land_Valhalla, field.LandID);
                    CheckOccupants(field);
                    int before = field.Creatures.Count;
                    var scroll = TestWorld.SpawnItem(hero, "Scroll_TimeStop", 1, true);
                    scroll.State = ItemState.is_Blessed;
                    game.DoPlayerAction(CreatureAction.caItemUse, scroll.UID);
                    game.ProcessGameStep();
                    Assert.AreEqual(1, hero.Turn);
                    Assert.IsNull(hero.FindItem("Scroll_TimeStop"));
                    Assert.IsTrue(game.TimeStop);
                    duration = hero.Effects.FindEffectByID(EffectID.eid_TimeStop).Duration;
                    Assert.GreaterOrEqual(duration, 99);
                    Assert.LessOrEqual(duration, 126);
                    count = field.Creatures.Count;
                    Console.WriteLine("Valhalla gate added {0} creatures, {1} turns left", count - before, duration);
                    Assert.GreaterOrEqual(count - before, 5);
                    Assert.LessOrEqual(count - before, 17);
                    CheckOccupants(field);
                    game.SaveGame(slot);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                using (var game = HarnessBootstrap.Init(root)) {
                    game.LoadGame(slot);
                    var hero = game.Player;
                    Assert.AreEqual(count, hero.CurrentField.Creatures.Count);
                    CheckOccupants(hero.CurrentField);
                    Assert.AreEqual(duration, hero.Effects.FindEffectByID(EffectID.eid_TimeStop).Duration);
                    TestWorld.RunTurns(game, 1);
                    Assert.AreEqual(duration - 1, hero.Effects.FindEffectByID(EffectID.eid_TimeStop).Duration);
                    CheckOccupants(hero.CurrentField);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
