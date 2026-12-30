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
using ZRLib.Map;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class WaterTrapTests
    {
        private static void CheckRing(AbstractMap map, int center, bool filled)
        {
            for (int x = center - 2; x <= center + 2; x++) {
                for (int y = 6; y <= 10; y++) {
                    bool interior = x > center - 2 && x < center + 2 && y > 6 && y < 10;
                    bool water = interior && (filled || x != center || y != 8);
                    Assert.AreEqual(water ? PlaceID.pid_Water : PlaceID.pid_Floor,
                        map.GetTile(x, y).BackBase, "Tile {0},{1}", x, y);
                }
            }
        }

        [Test]
        public void Chamber_EmptyBorderFloodsBeforeOccupiedCenter()
        {
            using (new SeededEngine(69))
            using (var game = DisruptionHornTests.Start()) {
                var field = DisruptionHornTests.Chamber(game);
                var hero = game.Player;
                int hunger = hero.Satiety;
                field.GetTile(8, 8).Foreground = PlaceID.pid_WaterTrap;
                QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtNorth);
                Assert.AreSame(hero, field.FindCreature(8, 8));
                Assert.AreEqual(hunger - 1, hero.Satiety);
                var flood = field.Effects.FindEffectByID(EffectID.eid_Flood);
                Assert.AreEqual(19, flood.Duration);
                CheckRing(field, 8, false);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);

                // Death replaces the turn counter. Check both clocks instead.
                game.DoPlayerAction(CreatureAction.caWait, 0);
                game.ProcessGameStep();
                Assert.AreEqual(hunger - 2, hero.Satiety);
                Assert.AreEqual(18, flood.Duration);
                Assert.AreEqual(CreatureState.Dead, hero.State);
                CheckRing(field, 8, true);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void LayerRoom_FloodReachesOccupantsAcrossFieldBoundary()
        {
            using (new SeededEngine(69))
            using (var game = DisruptionHornTests.Start()) {
                int edge = StaticData.FieldWidth;
                var layer = game.GetLayerByID(GlobalVars.Layer_Svartalfheim2);
                var west = layer.GetField(0, 0);
                var east = layer.GetField(1, 0);
                foreach (var field in new[] { west, east }) {
                    field.Creatures.Clear();
                    field.FillBackground(PlaceID.pid_Floor);
                    field.FillForeground(PlaceID.pid_Undefined);
                }
                var room = new DungeonRoom(game, layer);
                room.SetArea(edge - 2, 6, edge + 2, 10);
                layer.Features.Add(room);
                game.Player.TransferTo(layer.EntryID, 1, 0, 0, 9, StaticData.MapArea, true, false);
                Assert.AreSame(room, game.Player.FindDungeonRoom());
                var rat = west.AddCreature(edge - 1, 8, game.FindDataEntry("Rat").GUID);
                var swimmer = west.AddCreature(edge - 1, 9, game.FindDataEntry("Wier").GUID);
                var bat = east.AddCreature(1, 7, game.FindDataEntry("FrostBat").GUID);
                bat.AddEffect(EffectID.eid_Paralysis, ItemState.is_Normal, EffectAction.ea_Persistent, 5, "");
                east.GetTile(0, 8).Foreground = PlaceID.pid_WaterTrap;
                QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtNorth);
                Assert.AreEqual(19, layer.Effects.FindEffectByID(EffectID.eid_Flood).Duration);
                Assert.IsNull(east.Effects.FindEffectByID(EffectID.eid_Flood));
                Assert.AreEqual(CreatureState.Dead, rat.State);
                Assert.AreEqual(CreatureState.Alive, swimmer.State);
                Assert.AreEqual(CreatureState.Alive, bat.State);
                CheckRing(layer, edge, false);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void SubmergedCorner_NoInteriorLeftWhileTimerExpires()
        {
            using (new SeededEngine(69))
            using (var game = DisruptionHornTests.Start()) {
                var field = DisruptionHornTests.Chamber(game);
                int x = StaticData.FieldWidth - 1, y = StaticData.FieldHeight - 1;
                var room = new DungeonRoom(game, field);
                room.SetArea(x - 2, y - 2, x, y);
                field.Features.Add(room);
                // Both the last interior cell and the corner beyond it are wet.
                // An unbounded search for the next ring would run off the field.
                field.GetTile(x - 1, y - 1).Background = PlaceID.pid_Water;
                field.GetTile(x, y).Background = PlaceID.pid_Water;
                var flood = new MapEffect(game, field, EffectID.eid_Flood, null, EffectAction.ea_EachTurn, 2, 0);
                flood.Ext = new EffectExt();
                flood.Ext.SetParam(EffectParams.ep_DunRoom, room);
                field.Effects.Add(flood);
                QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
                Assert.AreEqual(1, flood.Duration);
                QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
                Assert.IsNull(field.Effects.FindEffectByID(EffectID.eid_Flood));
                Assert.AreEqual(PlaceID.pid_Floor, field.GetTile(x - 1, y).BackBase);
                Assert.AreEqual(PlaceID.pid_Floor, field.GetTile(x, y - 1).BackBase);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
