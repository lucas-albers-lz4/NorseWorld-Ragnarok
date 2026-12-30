using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using NWR.Universe;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class DisruptionHornTests
    {
        private const string Horn = "DisruptionHorn";
        private const int Slot = SaveLoadScenarios.TestSlot;

        internal static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            var game = TravelTests.Load();
            TestWorld.SpawnItem(game.Player, Horn, 1, true).State = ItemState.is_Normal;
            return game;
        }

        // Stage a field-owned cave room with an open south door and one loose tool.
        internal static NWField Chamber(NWGameSpace game)
        {
            int layer = GlobalVars.Layer_Svartalfheim1;
            var field = game.GetField(layer, 1, 2);
            field.Creatures.Clear();
            field.Items.Clear();
            field.Features.Clear();
            field.FillBackground(PlaceID.pid_Floor);
            field.FillForeground(PlaceID.pid_Undefined);
            var room = new DungeonRoom(game, field);
            room.SetArea(6, 6, 10, 10);
            field.Features.Add(room);
            room.AddDoor(8, 10, Directions.DtSouth, DoorState.Opened);
            for (int y = 6; y <= 10; y++)
                for (int x = 6; x <= 10; x++)
                    field.GetTile(x, y).Foreground = NWField.GetBuildPlaceKind(x, y, room.Area, false);
            field.GetTile(8, 10).Foreground = PlaceID.pid_DoorS;
            field.Normalize(); // Open cave doors become gaps in the perimeter.
            var hero = game.Player;
            hero.TransferTo(layer, 1, 2, 8, 9, StaticData.MapArea, true, false);
            Assert.AreSame(room, hero.FindDungeonRoom());
            var tool = TestWorld.SpawnItem(hero, "PickAxe", 1, true);
            QuestAcquisitionTests.Act(game, CreatureAction.caItemDrop, tool.UID);
            Assert.AreSame(field, tool.Owner);
            return field;
        }

        internal static Effect Sound(NWGameSpace game)
        {
            var hero = game.Player;
            var horn = hero.FindItem(Horn);
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, Horn));
            QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, horn.UID);
            Assert.AreSame(horn, hero.FindItem(Horn));
            Assert.AreSame(hero, horn.Owner);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            return hero.CurrentField.Effects.FindEffectByID(EffectID.eid_CrushRoof);
        }

        internal static void CheckDoor(NWField field)
        {
            Assert.AreEqual(PlaceID.pid_WallS, field.GetTile(7, 10).ForeBase);
            Assert.AreEqual(PlaceID.pid_Undefined, field.GetTile(8, 10).ForeBase);
            Assert.AreEqual(PlaceID.pid_WallS, field.GetTile(9, 10).ForeBase);
            Assert.AreEqual(PlaceID.pid_Undefined, field.GetTile(8, 11).ForeBase);
            var tool = (Item)field.FindItem(8, 9);
            Assert.AreEqual("PickAxe", tool.Entry.Sign);
            Assert.AreSame(field, tool.Owner);
            Assert.AreEqual(1, tool.Count);
        }

        [Test]
        public void Chamber_EscapeOrSoundFromDoorThenReuseAfterCollapse()
        {
            foreach (bool doorway in new[] { false, true }) {
                using (new SeededEngine(69))
                using (var game = Start()) {
                    var field = Chamber(game);
                    var hero = game.Player;
                    if (doorway) QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtSouth);
                    Assert.AreEqual(doorway ? 10 : 9, hero.PosY);
                    var rat = field.AddCreature(7, 7, game.FindDataEntry("Rat").GUID);
                    rat.AddEffect(EffectID.eid_Paralysis, ItemState.is_Normal, EffectAction.ea_Persistent, 20, "");
                    int before = hero.Turn;
                    var roof = Sound(game);
                    Assert.IsNotNull(roof);
                    int remaining = roof.Duration;
                    Assert.That(remaining, Is.InRange(2, 6));
                    CollectionAssert.Contains(((TestHost)GlobalVars.nwrHost).Messages, BaseLocale.GetStr(RS.rs_CeilingCracks));
                    for (int i = remaining; i > 0; --i) {
                        Assert.AreEqual(i, roof.Duration);
                        Assert.AreEqual(CreatureState.Alive, rat.State);
                        Assert.AreEqual(PlaceID.pid_Undefined, field.GetTile(8, 9).ForeBase);
                        if (hero.PosY == 9) QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtSouth);
                        else QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
                    }
                    Console.WriteLine("Horn doorway={0} collapse after {1} turns including use", doorway, hero.Turn - before);
                    Assert.AreEqual(before + 1 + remaining, hero.Turn);
                    Assert.AreEqual(10, hero.PosY);
                    Assert.AreEqual(CreatureState.Dead, rat.State);
                    Assert.IsNull(field.Effects.FindEffectByID(EffectID.eid_CrushRoof));
                    for (int y = 7; y <= 9; y++)
                        for (int x = 7; x <= 9; x++)
                            Assert.AreEqual(PlaceID.pid_Rubble, field.GetTile(x, y).ForeBase);
                    CheckDoor(field);
                    var second = Sound(game);
                    Assert.IsNotNull(second);
                    int waits = second.Duration - 1;
                    QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtSouth);
                    Assert.AreEqual(11, hero.PosY);
                    TestWorld.RunTurns(game, waits);
                    Assert.IsNull(field.Effects.FindEffectByID(EffectID.eid_CrushRoof));
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = TravelTests.Load()) {
                    var field = game.Player.CurrentField;
                    Assert.AreEqual(11, game.Player.PosY);
                    Assert.IsNull(field.Effects.FindEffectByID(EffectID.eid_CrushRoof));
                    Assert.IsNotNull(field.FindDungeonRoom(8, 9));
                    CheckDoor(field);
                    Assert.AreEqual(PlaceID.pid_Rubble, field.GetTile(8, 9).ForeBase);
                    Assert.AreEqual(1, QuestAcquisitionTests.CountItems(game.Player, Horn));
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        // Generate the room on the layer, then open the save in a fresh engine.
        [Test]
        public void GeneratedCave_ReloadPreservesRoomAndFatalCountdown()
        {
            using (new SeededEngine(69)) {
                int remaining, turn, x, y, roomCount;
                using (var game = Start()) {
                    var layer = game.GetLayerByID(GlobalVars.Layer_Svartalfheim2);
                    using (new SeededEngine(238)) layer.InitLayer();
                    roomCount = layer.Features.Count;
                    Assert.Greater(roomCount, 0);
                    var room = (DungeonRoom)layer.Features[0];
                    x = room.Area.Left + 1;
                    y = room.Area.Top + 1;
                    int fx = x / StaticData.FieldWidth, fy = y / StaticData.FieldHeight;
                    var field = layer.GetField(fx, fy);
                    field.Creatures.Clear();
                    game.Player.TransferTo(layer.EntryID, fx, fy, x % StaticData.FieldWidth,
                        y % StaticData.FieldHeight, StaticData.MapArea, true, false);
                    Assert.AreSame(room, game.Player.FindDungeonRoom());
                    Assert.IsNull(Sound(game)); // This room belongs to the layer.
                    remaining = layer.Effects.FindEffectByID(EffectID.eid_CrushRoof).Duration;
                    Assert.That(remaining, Is.InRange(2, 6));
                    turn = game.Player.Turn;
                    Console.WriteLine("Generated rooms={0}, tile={1},{2}, pending={3}", roomCount, x, y, remaining);
                    game.SaveGame(Slot);
                    // Continue the exact saved timeline without reloading first.
                    TestWorld.RunTurns(game, remaining - 1);
                    Assert.AreEqual(CreatureState.Alive, game.Player.State);
                    TestWorld.RunTurns(game, 1);
                    Assert.AreEqual(CreatureState.Dead, game.Player.State);
                    Assert.AreEqual(PlaceID.pid_Rubble, layer.GetTile(x, y).ForeBase);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    var field = hero.CurrentField;
                    Assert.AreEqual(turn, hero.Turn);
                    Assert.AreEqual(GlobalVars.Layer_Svartalfheim2, hero.LayerID);
                    Assert.AreEqual(x, field.Coords.X * StaticData.FieldWidth + hero.PosX);
                    Assert.AreEqual(y, field.Coords.Y * StaticData.FieldHeight + hero.PosY);
                    Assert.AreEqual(roomCount, field.Layer.Features.Count);
                    Assert.AreSame(field.Layer.Features[0], hero.FindDungeonRoom());
                    Assert.IsNull(field.Effects.FindEffectByID(EffectID.eid_CrushRoof));
                    CheckRoof(field.Layer.Effects, hero.FindDungeonRoom(), remaining);
                    TestWorld.RunTurns(game, remaining - 1);
                    Assert.AreEqual(CreatureState.Alive, hero.State);
                    Assert.AreEqual(turn + remaining - 1, hero.Turn);
                    TestWorld.RunTurns(game, 1);
                    Assert.AreEqual(CreatureState.Dead, hero.State);
                    Assert.AreEqual(PlaceID.pid_Rubble, field.Layer.GetTile(x, y).ForeBase);
                    Assert.IsNull(field.Layer.Effects.FindEffectByID(EffectID.eid_CrushRoof));
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        private static void CheckRoof(EffectsList effects, DungeonRoom room, int remaining)
        {
            Assert.AreEqual(1, effects.Count);
            var roof = (MapEffect)effects.FindEffectByID(EffectID.eid_CrushRoof);
            Assert.IsNotNull(roof);
            Assert.AreSame(room.Owner, roof.Owner);
            Assert.AreSame(room, roof.Ext.GetParam(EffectParams.ep_DunRoom));
            Assert.AreEqual(remaining, roof.Duration);
            Assert.AreEqual(EffectAction.ea_LastTurn, roof.Action);
        }

        [Test]
        public void Chamber_SaveBeforeUseThenReloadOneTurnBeforeCollapse()
        {
            using (new SeededEngine(69)) {
                using (var game = Start()) {
                    Chamber(game);
                    game.SaveGame(Slot);
                }
                using (var game = TravelTests.Load()) {
                    var field = game.Player.CurrentField;
                    var room = game.Player.FindDungeonRoom();
                    Assert.IsNotNull(room);
                    Assert.AreSame(field, room.Owner);
                    Assert.AreEqual(1, room.Doors.Count);
                    var door = room.Doors[0];
                    Assert.AreEqual(8, door.X);
                    Assert.AreEqual(10, door.Y);
                    Assert.AreEqual(Directions.DtSouth, door.Dir);
                    Assert.AreEqual(DoorState.Opened, door.State);
                    CheckDoor(field);
                    Assert.AreEqual(0, field.Effects.Count);
                    var roof = Sound(game);
                    QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtSouth);
                    TestWorld.RunTurns(game, roof.Duration - 1);
                    Assert.AreEqual(1, roof.Duration);
                    game.SaveGame(Slot);
                }
                using (var game = TravelTests.Load()) {
                    var field = game.Player.CurrentField;
                    CheckRoof(field.Effects, game.Player.FindDungeonRoom(), 1);
                    Assert.AreEqual(0, field.Layer.Effects.Count);
                    Assert.AreEqual(PlaceID.pid_Undefined, field.GetTile(8, 9).ForeBase);
                    TestWorld.RunTurns(game, 1);
                    Assert.AreEqual(CreatureState.Alive, game.Player.State);
                    Assert.AreEqual(PlaceID.pid_Rubble, field.GetTile(8, 9).ForeBase);
                    Assert.AreEqual(0, field.Effects.Count);
                    CheckDoor(field);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void Chamber_OverlappingUsesKeepBothTimersSeparateFromFlood()
        {
            using (new SeededEngine(69))
            using (var game = Start()) {
                var field = Chamber(game);
                var first = Sound(game);
                Sound(game);
                var turns = new[] { first.Duration, field.Effects[1].Duration };
                // Stage Flood before its first tick alongside two active roof timers.
                EffectsFactory.e_WaterTrap(EffectID.eid_WaterTrap, game.Player, null, ItemState.is_Normal, InvokeMode.im_Use, null);
                game.SaveGame(Slot);
                Assert.AreEqual(3, field.Effects.Count);
                Assert.IsNotNull(field.Effects.FindEffectByID(EffectID.eid_Flood));

                game.LoadGame(Slot);
                Assert.AreEqual(3, field.Effects.Count);
                var room = game.Player.FindDungeonRoom();
                Assert.IsNotNull(room);
                for (int i = 0; i < 2; i++) {
                    var effect = (MapEffect)field.Effects[i];
                    Assert.AreEqual((int)EffectID.eid_CrushRoof, effect.CLSID);
                    Assert.AreSame(room, effect.Ext.GetParam(EffectParams.ep_DunRoom));
                    Assert.AreEqual(turns[i], effect.Duration);
                }
                CheckFlood(field.Effects[2], room, 20);
                QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtSouth);
                int elapsed = Math.Max(turns[0], turns[1]);
                TestWorld.RunTurns(game, elapsed - 1);
                Assert.AreEqual(CreatureState.Alive, game.Player.State);
                Assert.AreEqual(1, field.Effects.Count);
                CheckFlood(field.Effects[0], room, 20 - elapsed);
                TestWorld.RunTurns(game, 20 - elapsed);
                Assert.AreEqual(0, field.Effects.Count);
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                Assert.AreEqual(0, field.Effects.Count);
                CheckDoor(field);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        internal static void CheckFlood(Effect effect, DungeonRoom room, int remaining)
        {
            Assert.AreEqual((int)EffectID.eid_Flood, effect.CLSID);
            Assert.AreSame(room.Owner, effect.Owner);
            Assert.AreSame(room, ((MapEffect)effect).Ext.GetParam(EffectParams.ep_DunRoom));
            Assert.AreEqual(EffectAction.ea_EachTurn, effect.Action);
            Assert.AreEqual(remaining, effect.Duration);
        }

        [Test]
        public void WaterTrap_FreshLoadContinuesFloodOnItsOriginalMap()
        {
            foreach (bool layerOwned in new[] { false, true }) {
                using (new SeededEngine(69)) {
                    int turn;
                    using (var game = Start()) {
                        var field = Chamber(game);
                        if (layerOwned) {
                            field.Features.Clear();
                            int x = field.Coords.X * StaticData.FieldWidth;
                            int y = field.Coords.Y * StaticData.FieldHeight;
                            var room = new DungeonRoom(game, field.Layer);
                            room.SetArea(x + 6, y + 6, x + 10, y + 10);
                            field.Layer.Features.Add(room);
                        }
                        field.GetTile(8, 8).Foreground = PlaceID.pid_WaterTrap;
                        game.SaveGame(9);
                        QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtNorth);
                        turn = game.Player.Turn;
                        var effects = layerOwned ? field.Layer.Effects : field.Effects;
                        Assert.AreEqual(1, effects.Count);
                        CheckFlood(effects[0], game.Player.FindDungeonRoom(), 19);
                        game.SaveGame(Slot);
                    }
                    using (var game = TravelTests.Load()) {
                        var field = game.Player.CurrentField;
                        var effects = layerOwned ? field.Layer.Effects : field.Effects;
                        var other = layerOwned ? field.Effects : field.Layer.Effects;
                        Assert.AreEqual(1, effects.Count);
                        CheckFlood(effects[0], game.Player.FindDungeonRoom(), 19);
                        game.LoadGame(9);
                        Assert.AreEqual(0, effects.Count);
                        Assert.AreEqual(PlaceID.pid_Floor, field.GetTile(7, 7).BackBase);
                        game.LoadGame(Slot);
                        Assert.AreEqual(1, effects.Count);
                        Assert.AreEqual(0, other.Count);
                        CheckFlood(effects[0], game.Player.FindDungeonRoom(), 19);
                        Assert.AreEqual(turn, game.Player.Turn);
                        Assert.AreEqual(PlaceID.pid_Water, field.GetTile(7, 7).BackBase);
                        Assert.AreEqual(PlaceID.pid_Floor, field.GetTile(8, 8).BackBase);
                        Assert.AreEqual(CreatureState.Alive, game.Player.State);
                        // Waiting checks the non-disposable trap again. Reloading must not.
                        int hunger = game.Player.Satiety;
                        var room = game.Player.FindDungeonRoom();
                        var original = effects[0];
                        game.DoPlayerAction(CreatureAction.caWait, 0);
                        game.ProcessGameStep();
                        Assert.AreEqual(2, effects.Count);
                        Assert.AreSame(original, effects[0]);
                        CheckFlood(effects[0], room, 18);
                        CheckFlood(effects[1], room, 19);
                        Assert.AreEqual(hunger - 1, game.Player.Satiety);
                        Assert.AreEqual(PlaceID.pid_Water, field.GetTile(8, 8).BackBase);
                        Assert.AreEqual(CreatureState.Dead, game.Player.State);
                        LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                    }
                }
            }
        }

        [Test]
        public void RegeneratingLayer_DiscardsPreviousRoomsAndPendingRoof()
        {
            using (new SeededEngine(69))
            using (var game = Start()) {
                var layer = game.GetLayerByID(GlobalVars.Layer_Svartalfheim3);
                var field = layer.GetField(0, 0);
                field.Creatures.Clear();
                field.FillBackground(PlaceID.pid_Floor);
                field.FillForeground(PlaceID.pid_Undefined);
                var old = new DungeonRoom(game, layer);
                old.SetArea(6, 6, 10, 10);
                layer.Features.Add(old);
                var home = game.Player.CurrentField;
                var start = game.Player.Location;
                game.Player.TransferTo(layer.EntryID, 0, 0, 8, 8, StaticData.MapArea, true, false);
                Assert.IsNull(Sound(game));
                Assert.AreEqual(1, layer.Effects.Count);
                game.Player.TransferTo(home.Layer.EntryID, home.Coords.X, home.Coords.Y,
                    start.X, start.Y, StaticData.MapArea, true, false);

                using (new SeededEngine(238)) layer.InitLayer();
                Assert.Greater(layer.Features.Count, 0);
                Assert.IsNull(game.FindEntity(old.UID));
                Assert.AreEqual(0, layer.Effects.Count);
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void CrossFieldRoom_SwitchSlotsWithoutInheritingFutureOrLegacyTimers()
        {
            using (new SeededEngine(69))
            using (var game = Start()) {
                int edge = StaticData.FieldWidth;
                var layer = game.GetLayerByID(GlobalVars.Layer_Svartalfheim2);
                for (int x = 0; x < 2; x++) {
                    var field = layer.GetField(x, 0);
                    field.Creatures.Clear();
                    field.FillBackground(PlaceID.pid_Floor);
                    field.FillForeground(PlaceID.pid_Undefined);
                }
                var other = new DungeonRoom(game, layer);
                other.SetArea(5, 6, 9, 10);
                layer.Features.Add(other);
                // Exact room and adjacent door from a generated Sage world.
                var passage = new DungeonRoom(game, layer);
                passage.SetArea(112, 48, 114, 52);
                passage.AddDoor(114, 47, Directions.DtEast, DoorState.Opened);
                layer.Features.Add(passage);
                var room = new DungeonRoom(game, layer);
                room.SetArea(edge - 2, 6, edge + 2, 10);
                layer.Features.Add(room);
                game.Player.TransferTo(layer.EntryID, 0, 0, edge - 1, 8, StaticData.MapArea, true, false);
                game.SaveGame(9);
                Assert.IsNull(Sound(game));
                var remaining = layer.Effects.FindEffectByID(EffectID.eid_CrushRoof).Duration;
                game.SaveGame(Slot);

                game.LoadGame(9);
                Assert.AreEqual(0, layer.Effects.Count);
                Assert.AreNotSame(room, game.Player.FindDungeonRoom());
                Assert.IsNull(game.FindEntity(room.UID));
                TestWorld.RunTurns(game, remaining);
                Assert.AreEqual(CreatureState.Alive, game.Player.State);
                Assert.IsNull(Sound(game));
                Assert.AreEqual(1, layer.Effects.Count);

                game.LoadGame(Slot);
                game.LoadGame(Slot);
                var loaded = game.Player.FindDungeonRoom();
                Assert.AreSame(layer.FindDungeonRoom(edge + 1, 8), loaded);
                CheckRoof(layer.Effects, loaded, remaining);
                TestWorld.RunTurns(game, remaining);
                Assert.AreEqual(PlaceID.pid_Rubble, layer.GetTile(edge - 1, 8).ForeBase);
                Assert.AreEqual(PlaceID.pid_Rubble, layer.GetTile(edge + 1, 8).ForeBase);
                var adjacent = layer.FindDungeonRoom(113, 50);
                Assert.AreEqual(1, adjacent.Doors.Count);
                Assert.AreEqual(114, adjacent.Doors[0].X);
                Assert.AreEqual(47, adjacent.Doors[0].Y);
                Assert.AreEqual(Directions.DtEast, adjacent.Doors[0].Dir);
                Assert.IsFalse(adjacent.InArea(114, 47));
                Assert.AreEqual(PlaceID.pid_Undefined, layer.GetTile(7, 8).ForeBase);
                Assert.AreEqual(0, layer.Effects.Count);

                game.LoadGame(Slot);
                SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", 9);
                game.LoadGame(9);
                Assert.AreEqual(0, layer.Features.Count);
                Assert.AreEqual(0, layer.Effects.Count);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void ForestAndBazaar_SpendOneTurnWithoutCrackingTheCeiling()
        {
            foreach (bool bazaar in new[] { false, true }) {
                using (new SeededEngine(69))
                using (var game = Start()) {
                    var hero = game.Player;
                    if (bazaar) {
                        hero.TransferTo(GlobalVars.Layer_Svartalfheim3, 2, 2, 11, 3, StaticData.MapArea, true, false);
                        Assert.AreEqual(GlobalVars.Field_Bazaar, hero.CurrentField.EntryID);
                    } else {
                        var forest = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
                        var point = forest.SearchFreeLocation();
                        hero.TransferTo(GlobalVars.Layer_Midgard, 4, 4, point.X, point.Y, StaticData.MapArea, true, false);
                        Assert.AreEqual(GlobalVars.Land_Forest, hero.CurrentField.LandID);
                    }
                    var field = hero.CurrentField;
                    Assert.IsNull(hero.FindDungeonRoom());
                    Assert.IsNull(Sound(game));
                    Assert.IsNull(field.Layer.Effects.FindEffectByID(EffectID.eid_CrushRoof));
                    CollectionAssert.DoesNotContain(((TestHost)GlobalVars.nwrHost).Messages, BaseLocale.GetStr(RS.rs_CeilingCracks));
                }
            }
        }
    }
}
