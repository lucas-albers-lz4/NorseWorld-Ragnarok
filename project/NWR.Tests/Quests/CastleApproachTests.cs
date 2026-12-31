using System;
using BSLib;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Quests
{
    // Reconstruct the outdoor return on slot8. Stage the position, Levitation,
    // one blessed Time Stop and one Phasing potion. Leave the map and actors intact.
    [TestFixture]
    public class CastleApproachTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        private static void WalkFromVillage(NWGameSpace game)
        {
            var hero = game.Player;
            var layer = hero.CurrentField.Layer;
            var castle = game.GetField(GlobalVars.Layer_Midgard, 5, 5);
            var goal = castle.GetLayerTileCoords(new ExtPoint(47, 9));
            int width = StaticData.FieldWidth, height = StaticData.FieldHeight;
            int start = hero.Turn;
            // The driver knows the terrain, traps and occupants. Replan after
            // each step until we can stop time for the final stretch to Gymir.
            while (true) {
                Assert.Less(hero.Turn - start, 300);
                Assert.AreSame(layer, hero.CurrentField.Layer);
                var here = hero.CurrentField.GetLayerTileCoords(hero.Location);
                if (here.Equals(goal)) break;
                if (goal.X - here.X <= 60 && !game.TimeStop) {
                    Act(game, CreatureAction.caItemUse, hero.FindItem("Scroll_TimeStop").UID);
                    Assert.IsTrue(game.TimeStop);
                }
                int dir = FieldPlay.Search(here, layer.Width, layer.Height, FieldPlay.Order, (x, y) => {
                    if (x / width < 2 || x / width > 5 || y / height < 2 || y / height > 5) return false;
                    var field = layer.GetField(x / width, y / height);
                    int tx = x % width, ty = y % height;
                    int fore = field.GetTile(tx, ty).ForeBase;
                    return fore != PlaceID.pid_Vortex && fore != PlaceID.pid_VortexStrange &&
                        !field.IsTrap(tx, ty) && field.FindCreature(tx, ty) == null && hero.CanMove(field, tx, ty);
                }, (x, y) => goal.Equals(x, y) ? 0 : -1, out _);
                Assert.AreNotEqual(Directions.DtNone, dir, "No path to Gymir on turn " + hero.Turn);
                Act(game, CreatureAction.caMove, dir);
            }
            Assert.AreSame(castle, hero.CurrentField);
            Assert.IsTrue(game.TimeStop);
            Assert.IsNull(hero.FindItem("Scroll_TimeStop"));
            Console.WriteLine("North of Gymir on turn {0} with {1} HP", hero.Turn, hero.HPCur);
        }

        private static void CheckCastle(NWGameSpace game, int y)
        {
            var hero = game.Player;
            var field = hero.CurrentField;
            Assert.AreSame(game.GetField(GlobalVars.Layer_Midgard, 5, 5), field);
            Assert.AreEqual(new ExtPoint(47, y), hero.Location);
            Assert.AreSame(hero, field.FindCreature(47, y));
            Assert.AreEqual(PlaceID.pid_Mountain, field.GetTile(47, 10).ForeBase);
            Assert.AreEqual(PlaceID.pid_WallN, field.GetTile(47, 11).ForeBase);
            Assert.AreEqual(PlaceID.pid_Floor, field.GetTile(47, 12).BackBase);
            var gymir = game.FindCreature(GlobalVars.cid_Gymir);
            Assert.AreSame(gymir, field.FindCreature(47, 13));
            Assert.AreEqual(CreatureState.Alive, gymir.State);
            Assert.AreSame(gymir, gymir.FindItem("Mimming").Owner);
            Assert.AreEqual(QuestItemState.None, game.CheckQuestItem(GlobalVars.iid_Mimming, GlobalVars.cid_Freyr));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void LevitationCrossesMountain_OnePotionCrossesCastleWallAndBackAfterReload()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            int phase, stop, turn, hp;
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                hero.TransferTo(GlobalVars.Layer_Midgard, 2, 2, 59, 11, StaticData.MapArea, true, false);
                Assert.IsFalse(hero.CanMove(game.GetField(GlobalVars.Layer_Midgard, 5, 5), 47, 10));
                hero.SetAbility(AbilityID.Ab_Levitation, 1);
                TestWorld.SpawnItem(hero, "Scroll_TimeStop", 1, true).State = ItemState.is_Blessed;
                TestWorld.SpawnItem(hero, "Potion_Phasing", 1, true).State = ItemState.is_Normal;
                Act(game, CreatureAction.caMove, Directions.DtEast);
                Assert.AreEqual(new ExtPoint(60, 11), hero.Location);
                WalkFromVillage(game);
                CheckCastle(game, 9);
                Act(game, CreatureAction.caMove, Directions.DtSouth);
                CheckCastle(game, 10);
                Assert.IsFalse(hero.CanMove(hero.CurrentField, 47, 11));
                Act(game, CreatureAction.caMove, Directions.DtSouth);
                CheckCastle(game, 10);
                Act(game, CreatureAction.caItemUse, hero.FindItem("Potion_Phasing").UID);
                Assert.IsTrue(hero.CanMove(hero.CurrentField, 47, 11));
                Act(game, CreatureAction.caMove, Directions.DtSouth);
                CheckCastle(game, 11);
                phase = hero.Effects.FindEffectByID(EffectID.eid_Phase).Duration;
                stop = hero.Effects.FindEffectByID(EffectID.eid_TimeStop).Duration;
                turn = hero.Turn;
                hp = hero.HPCur;
                game.SaveGame(Slot);
            }
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                CheckCastle(game, 11);
                Assert.AreEqual(turn, hero.Turn);
                Assert.AreEqual(phase, hero.Effects.FindEffectByID(EffectID.eid_Phase).Duration);
                Assert.AreEqual(stop, hero.Effects.FindEffectByID(EffectID.eid_TimeStop).Duration);
                Assert.IsNull(hero.FindItem("Potion_Phasing"));
                Assert.AreEqual(1, CountItems(hero, "Vial"));
                Act(game, CreatureAction.caMove, Directions.DtSouth);
                CheckCastle(game, 12);
                Assert.IsTrue(hero.IsNear(game.FindCreature(GlobalVars.cid_Gymir).Location));
                for (int y = 11; y >= 9; y--) {
                    Act(game, CreatureAction.caMove, Directions.DtNorth);
                    CheckCastle(game, y);
                }
                Assert.AreEqual(turn + 4, hero.Turn);
                Assert.AreEqual(phase - 4, hero.Effects.FindEffectByID(EffectID.eid_Phase).Duration);
                Assert.AreEqual(stop - 4, hero.Effects.FindEffectByID(EffectID.eid_TimeStop).Duration);
                Assert.AreEqual(hp, hero.HPCur);
            }
        }
    }
}
