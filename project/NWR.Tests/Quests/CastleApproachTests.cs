using System;
using BSLib;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Database;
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
    // two blessed Time Stops, one Phasing potion, Insulation, Recall and Ashes.
    // Leave the map and actors intact.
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
            Assert.AreEqual(1, CountItems(hero, "Scroll_TimeStop"));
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
            ExtPoint landing;
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                hero.TransferTo(GlobalVars.Layer_Midgard, 2, 2, 59, 11, StaticData.MapArea, true, false);
                Assert.IsFalse(hero.CanMove(game.GetField(GlobalVars.Layer_Midgard, 5, 5), 47, 10));
                hero.Strength = 55;
                hero.SetAbility(AbilityID.Ab_Levitation, 1);
                for (int i = 0; i < 2; i++)
                    TestWorld.SpawnItem(hero, "Scroll_TimeStop", 1, true).State = ItemState.is_Blessed;
                TestWorld.SpawnItem(hero, "Scroll_Recall", 1, true).State = ItemState.is_Normal;
                TestWorld.SpawnItem(hero, "Ring_Ashes", 1, true).State = ItemState.is_Normal;
                TestWorld.SpawnItem(hero, "Ring_Insulation", 1, true).State = ItemState.is_Normal;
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
            // Start the existing Gioll stream after loading the border save.
            // Continue it through Niflheim, Recall, Bifrost and delivery.
            var atGioll = TravelTests.Load();
            using var stream = new SeededEngine(65);
            using (var game = atGioll) {
                CheckEscape(game);
                Assert.AreEqual(turn, game.Player.Turn);
                Assert.AreEqual(hp, game.Player.HPCur);
                Assert.AreEqual(stop, game.Player.Effects.FindEffectByID(EffectID.eid_TimeStop).Duration);
                Console.WriteLine("Gioll with Mimming on turn {0}, HP {1}, Time Stop {2}", turn, hp, stop);

                TakeStairsWithMimming(game);
                CheckLanding(game);
                turn = game.Player.Turn;
                hp = game.Player.HPCur;
                landing = game.Player.Location;
                game.SaveGame(Slot);
            }
            using (var game = TravelTests.Load()) {
                CheckLanding(game);
                Assert.AreEqual(turn, game.Player.Turn);
                Assert.AreEqual(hp, game.Player.HPCur);
                Assert.AreEqual(landing, game.Player.Location);
                Console.WriteLine("Niflheim {0} with Mimming on turn {1}, HP {2}", landing, turn, hp);

                var hero = game.Player;
                Assert.IsNull(hero.Memory.Find("RecallPos"));
                Act(game, CreatureAction.caItemUse, hero.FindItem("Scroll_Recall").UID);
                CheckVillage(game);
                landing = hero.Location;
                turn = hero.Turn;
                Console.WriteLine("Recall to the village at {0} on turn {1}", landing, turn);
                game.SaveGame(Slot);
            }
            using (var game = TravelTests.Load()) {
                CheckVillage(game);
                Assert.AreEqual(landing, game.Player.Location);
                Assert.AreEqual(turn, game.Player.Turn);
                CrossAndDeliver(game);
                CheckDelivery(game);
                turn = game.Player.Turn;
                hp = game.Player.HPCur;
                game.SaveGame(Slot);
            }
            using (var game = TravelTests.Load()) {
                CheckDelivery(game);
                Assert.AreEqual(turn, game.Player.Turn);
                Assert.AreEqual(hp, game.Player.HPCur);
                Console.WriteLine("Freyr retained Mimming after reload on turn {0}, HP {1}", turn, hp);
            }
        }

        private static void CheckVillage(NWGameSpace game)
        {
            var hero = game.Player;
            Assert.AreSame(game.GetField(GlobalVars.Layer_Midgard, 2, 2), hero.CurrentField);
            Assert.IsNull(hero.FindItem("Scroll_Recall"));
            Assert.IsFalse(game.BifrostCollapsed);
            Assert.AreEqual(1, CountItems(hero, "Mimming"));
            Assert.AreSame(hero.FindItem("Mimming"), hero.PrimaryWeapon);
            Assert.AreEqual(QuestItemState.Founded, game.CheckQuestItem(GlobalVars.iid_Mimming, GlobalVars.cid_Freyr));
            Assert.IsFalse(QuestValidationTests.RequireQuest(game, GlobalVars.iid_Mimming).IsComplete);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static void CrossAndDeliver(NWGameSpace game)
        {
            var hero = game.Player;
            var sword = hero.PrimaryWeapon;
            Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Heat));
            Act(game, CreatureAction.caItemWear, hero.FindItem("Ring_Ashes").UID);
            Assert.Greater(hero.GetAbility(AbilityID.Resist_Heat), 0);
            var bridge = game.GetField(GlobalVars.Layer_Midgard, 1, 6);
            OdinRoute.Walk(hero, bridge.GetLayerTileCoords(new ExtPoint(46, 1)));
            Assert.AreSame(bridge, hero.CurrentField);
            Assert.IsFalse(game.BifrostCollapsed);
            Assert.AreSame(sword, hero.PrimaryWeapon);
            Act(game, CreatureAction.caMove, Directions.DtNorth);
            Assert.IsTrue(game.BifrostCollapsed);
            Assert.AreEqual(GlobalVars.Land_Valhalla, hero.CurrentField.LandID);
            Console.WriteLine("Crossed Bifrost on turn " + hero.Turn);

            var freyr = game.FindCreature(GlobalVars.cid_Freyr);
            FieldPlay.Approach(game, freyr, 180, () => hero.FindItem("Mimming") == null);
            if (hero.FindItem("Mimming") != null) Act(game, CreatureAction.caWait, 0);
            Assert.AreSame(sword, freyr.FindItem("Mimming"));
        }

        private static void CheckDelivery(NWGameSpace game)
        {
            var hero = game.Player;
            var freyr = game.FindCreature(GlobalVars.cid_Freyr);
            Assert.AreEqual(CreatureState.Alive, hero.State);
            Assert.AreEqual(GlobalVars.Land_Valhalla, hero.CurrentField.LandID);
            Assert.IsTrue(game.BifrostCollapsed);
            Assert.IsFalse(game.TimeStop);
            Assert.IsFalse(game.IsRagnarok);
            Assert.IsNull(hero.FindItem("Mimming"));
            Assert.AreEqual(1, CountItems(freyr, "Mimming"));
            Assert.AreSame(freyr, freyr.FindItem("Mimming").Owner);
            Assert.AreEqual(QuestItemState.Completed, game.CheckQuestItem(GlobalVars.iid_Mimming, GlobalVars.cid_Freyr));
            var quest = QuestValidationTests.RequireQuest(game, GlobalVars.iid_Mimming);
            Assert.AreEqual(QuestItemState.Completed, quest.Stage);
            Assert.IsTrue(quest.IsComplete);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static void TakeStairsWithMimming(NWGameSpace game)
        {
            var hero = game.Player;
            var field = hero.CurrentField;
            var guard = game.FindCreature(GlobalVars.cid_Harbard);
            Assert.AreSame(guard, field.FindCreature(63, 8));
            Assert.AreEqual(PlaceID.pid_StairsDown, field.GetTile(63, 8).ForeBase);

            // The castle scroll may run out en route. Reading the second one
            // at Gioll also opens a magic gate. Route around the new occupants.
            int before = field.Creatures.Count;
            Act(game, CreatureAction.caItemUse, hero.FindItem("Scroll_TimeStop").UID);
            Assert.Greater(field.Creatures.Count, before);
            Assert.IsNull(hero.FindItem("Scroll_TimeStop"));
            FieldPlay.Approach(game, guard, 25);
            int dir = Directions.GetDirByCoords(hero.PosX, hero.PosY, 63, 8);
            var mace = hero.PrimaryWeapon;
            var sword = hero.FindItem("Mimming");
            Assert.AreEqual("Mace", mace.Entry.Sign);
            Assert.IsFalse(mace.Entry.Flags.Contains(ItemFlags.if_MagicWeapon));
            Assert.IsTrue(sword.Entry.Flags.Contains(ItemFlags.if_MagicWeapon));
            int health = guard.HPCur;
            var messages = ((TestHost)GlobalVars.nwrHost).Messages;
            messages.Clear();
            Act(game, CreatureAction.caAttackMelee, dir);
            Assert.AreEqual(health, guard.HPCur);
            CollectionAssert.Contains(messages, BaseLocale.GetStr(RS.rs_ThisCreatureCanOnlyBeHitWithMagicalWeapons));

            Act(game, CreatureAction.caItemRemove, mace.UID);
            Act(game, CreatureAction.caItemWear, sword.UID);
            Assert.AreSame(sword, hero.PrimaryWeapon);
            int start = hero.Turn;
            while (guard.State == CreatureState.Alive) {
                Assert.Less(hero.Turn - start, 60);
                Assert.IsTrue(game.TimeStop);
                Assert.AreSame(guard, field.FindCreature(63, 8));
                Act(game, CreatureAction.caAttackMelee, dir);
            }
            Assert.AreEqual(CreatureState.Dead, guard.State);
            Assert.AreSame(hero, guard.LastAttacker);
            Console.WriteLine("Harbard, {0} HP, defeated in {1} Mimming swings on turn {2}",
                health, hero.Turn - start, hero.Turn);

            Act(game, CreatureAction.caMove, dir);
            Assert.AreEqual(new ExtPoint(63, 8), hero.Location);
            Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Cold));
            Act(game, CreatureAction.caItemWear, hero.FindItem("Ring_Insulation").UID);
            Assert.Greater(hero.GetAbility(AbilityID.Resist_Cold), 0);
            Act(game, CreatureAction.caMove, Directions.DtNadir);
        }

        private static void CheckLanding(NWGameSpace game)
        {
            var hero = game.Player;
            Assert.AreSame(game.GetField(GlobalVars.Layer_Niflheim, 2, 0), hero.CurrentField);
            Assert.AreEqual(CreatureState.Alive, hero.State);
            Assert.IsTrue(game.TimeStop);
            Assert.IsTrue(hero.FindItem("Ring_Insulation").InUse);
            Assert.Greater(hero.GetAbility(AbilityID.Resist_Cold), 0);
            Assert.AreEqual(1, CountItems(hero, "Mimming"));
            Assert.AreSame(hero.FindItem("Mimming"), hero.PrimaryWeapon);
            Assert.AreEqual(QuestItemState.Founded, game.CheckQuestItem(GlobalVars.iid_Mimming, GlobalVars.cid_Freyr));
            Assert.AreEqual(CreatureState.Dead, game.FindCreature(GlobalVars.cid_Harbard).State);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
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
