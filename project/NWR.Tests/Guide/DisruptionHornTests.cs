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

        private static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            var game = TravelTests.Load();
            TestWorld.SpawnItem(game.Player, Horn, 1, true).State = ItemState.is_Normal;
            return game;
        }

        // Stage a field-owned cave room with an open south door and one loose tool.
        private static NWField Chamber(NWGameSpace game)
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

        private static Effect Sound(NWGameSpace game)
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

        private static void CheckDoor(NWField field)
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
                    CheckDoor(field);
                    Assert.AreEqual(PlaceID.pid_Rubble, field.GetTile(8, 9).ForeBase);
                    Assert.AreEqual(1, QuestAcquisitionTests.CountItems(game.Player, Horn));
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        // Generate the room on the layer, then open the save in a fresh engine.
        [Test]
        public void GeneratedCave_ReloadLosesBothRoomAndPendingRoof()
        {
            using (new SeededEngine(69)) {
                int remaining, turn, x, y;
                using (var game = Start()) {
                    var layer = game.GetLayerByID(GlobalVars.Layer_Svartalfheim2);
                    using (new SeededEngine(238)) layer.InitLayer();
                    int roomCount = layer.Features.Count;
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
                    Assert.IsNull(hero.FindDungeonRoom());
                    Assert.AreEqual(0, field.Layer.Features.Count);
                    Assert.IsNull(field.Layer.Effects.FindEffectByID(EffectID.eid_CrushRoof));
                    TestWorld.RunTurns(game, remaining);
                    Assert.AreEqual(turn + remaining, hero.Turn);
                    Assert.AreEqual(CreatureState.Alive, hero.State);
                    Assert.AreNotEqual(PlaceID.pid_Rubble, field.Layer.GetTile(x, y).ForeBase);
                    Assert.IsNull(Sound(game));
                    Assert.IsNull(field.Layer.Effects.FindEffectByID(EffectID.eid_CrushRoof));
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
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
