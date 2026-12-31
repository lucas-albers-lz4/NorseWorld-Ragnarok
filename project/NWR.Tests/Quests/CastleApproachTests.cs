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
    // Reconstruct the outdoor return on slot8. Stage the position, Strength 55, Levitation,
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
                // Keep enough of the scroll for the longest normal Phase roll
                // and the fight, but read it before entering Jotenheim.
                if (goal.X - here.X <= 32 && !game.TimeStop) {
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
                hero.Strength = 55;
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

                TakeMimmingAndLeave(game);
                CheckEscape(game);
                turn = hero.Turn;
                hp = hero.HPCur;
                stop = hero.Effects.FindEffectByID(EffectID.eid_TimeStop).Duration;
                game.SaveGame(Slot);
            }
            using (var game = TravelTests.Load()) {
                CheckEscape(game);
                Assert.AreEqual(turn, game.Player.Turn);
                Assert.AreEqual(hp, game.Player.HPCur);
                Assert.AreEqual(stop, game.Player.Effects.FindEffectByID(EffectID.eid_TimeStop).Duration);
                Console.WriteLine("Gioll with Mimming on turn {0}, HP {1}, Time Stop {2}", turn, hp, stop);
            }
        }

        private static void TakeMimmingAndLeave(NWGameSpace game)
        {
            // Re-enter on the same dose. Let Phase expire on the floor to
            // remove its accuracy penalty before attacking with the starting mace.
            var hero = game.Player;
            for (int y = 10; y <= 12; y++) {
                Act(game, CreatureAction.caMove, Directions.DtSouth);
                CheckCastle(game, y);
            }
            int remaining = hero.Effects.FindEffectByID(EffectID.eid_Phase).Duration;
            for (int i = 0; i < remaining; i++) Act(game, CreatureAction.caWait, 0);
            Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Phase));
            Assert.IsFalse(hero.CanMove(hero.CurrentField, 47, 11));
            Assert.AreEqual("Mace", hero.PrimaryWeapon.Entry.Sign);
            var gymir = game.FindCreature(GlobalVars.cid_Gymir);
            var sword = gymir.FindItem("Mimming");
            int start = hero.Turn, health = gymir.HPCur;
            while (gymir.State == CreatureState.Alive) {
                Assert.Less(hero.Turn - start, 25);
                Assert.IsTrue(game.TimeStop);
                Assert.AreSame(gymir, hero.CurrentField.FindCreature(47, 13));
                Act(game, CreatureAction.caAttackMelee, Directions.DtSouth);
            }
            Assert.AreEqual(CreatureState.Dead, gymir.State);
            Assert.AreSame(hero, gymir.LastAttacker);
            Assert.AreSame(sword, hero.CurrentField.Items.FindByCLSID(GlobalVars.iid_Mimming));
            Assert.AreEqual(new ExtPoint(47, 13), sword.Location);
            Console.WriteLine("Gymir, {0} HP, defeated in {1} mace swings on turn {2}",
                health, hero.Turn - start, hero.Turn);
            Act(game, CreatureAction.caMove, Directions.DtSouth);
            Assert.AreEqual(sword.Location, hero.Location);
            Act(game, CreatureAction.caItemPickup, sword.UID);
            Assert.AreSame(sword, hero.FindItem("Mimming"));

            // With the north wall solid again, leave by the actual south door
            // and fly over the trees into the adjacent Gioll River field.
            Assert.AreEqual(PlaceID.pid_DoorS, hero.CurrentField.GetTile(47, 14).ForeBase);
            Assert.AreEqual(PlaceID.pid_Tree, hero.CurrentField.GetTile(47, 15).ForeBase);
            for (int y = 14; y < StaticData.FieldHeight; y++) {
                Act(game, CreatureAction.caMove, Directions.DtSouth);
                Assert.AreEqual(new ExtPoint(47, y), hero.Location);
            }
            Act(game, CreatureAction.caMove, Directions.DtSouth);
        }

        private static void CheckEscape(NWGameSpace game)
        {
            var hero = game.Player;
            Assert.AreSame(game.GetField(GlobalVars.Layer_Midgard, 5, 6), hero.CurrentField);
            Assert.AreEqual(new ExtPoint(47, 0), hero.Location);
            Assert.AreEqual(CreatureState.Alive, hero.State);
            Assert.IsTrue(game.TimeStop);
            Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Phase));
            var gymir = game.FindCreature(GlobalVars.cid_Gymir);
            Assert.AreEqual(CreatureState.Dead, gymir.State);
            Assert.IsNull(gymir.FindItem("Mimming"));
            Assert.AreEqual(1, CountItems(hero, "Mimming"));
            Assert.AreSame(hero, hero.FindItem("Mimming").Owner);
            Assert.IsNull(game.GetField(GlobalVars.Layer_Midgard, 5, 5).Items.FindByCLSID(GlobalVars.iid_Mimming));
            Assert.AreEqual(QuestItemState.Founded, game.CheckQuestItem(GlobalVars.iid_Mimming, GlobalVars.cid_Freyr));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
