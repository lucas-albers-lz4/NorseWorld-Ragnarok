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
using NWR.Tests.Quests;
using NWR.Universe;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    // LAND-10, printed pp. 60–61. Stage the approach and an ordinary ring
    // on the old fixture volcano as a control for the new world test.
    [TestFixture]
    public class WastelandAccessTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private const string Loot = "Ring_Ashes";
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;
        private static TestHost Host => (TestHost)GlobalVars.nwrHost;

        private static Item Supply(Player hero, string sign)
        {
            var item = TestWorld.SpawnItem(hero, sign, 1, true);
            Assert.IsNotNull(item, sign);
            item.State = ItemState.is_Normal;
            return item;
        }

        private static Item Approach(NWGameSpace game)
        {
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            game.LoadGame(Slot);
            var hero = game.Player;
            var field = game.GetField(GlobalVars.Layer_Wasteland, 0, 0);
            Assert.AreEqual(GlobalVars.Land_Wasteland, field.LandID);
            var peak = ExtPoint.Empty;
            for (int y = 0; y < field.Height; y++)
                for (int x = 0; x < field.Width; x++)
                    if (field.GetTile(x, y).ForeBase == PlaceID.pid_Vulcan) {
                        Assert.IsTrue(peak.IsEmpty);
                        peak = new ExtPoint(x, y);
                    }
            Assert.IsFalse(peak.IsEmpty);
            Console.WriteLine("Wasteland slot8 volcano {0}, field items {1}", peak, field.Items.Count);
            Assert.IsNull(field.FindItem(peak.X, peak.Y), "No generated summit loot in this fixture");
            Assert.IsNull(field.FindCreature(peak.X, peak.Y));
            var approach = ExtPoint.Empty;
            foreach (int direction in FieldPlay.Order) {
                var step = Directions.Data[direction];
                int x = peak.X + step.DX, y = peak.Y + step.DY;
                var tile = field.GetTile(x, y);
                if (tile.BackBase != PlaceID.pid_Lava || tile.ForeBase != PlaceID.pid_Undefined ||
                    field.FindCreature(x, y) != null || !hero.CanMove(field, x, y)) continue;
                approach = new ExtPoint(x, y);
                break;
            }
            Assert.IsFalse(approach.IsEmpty);
            Console.WriteLine("Approach {0}", approach);
            Assert.AreEqual(PlaceID.pid_Lava, field.GetTile(peak.X, peak.Y).BackBase);
            Assert.IsNull(hero.FindItem(Loot));
            Assert.IsNull(field.Items.FindByCLSID(game.FindDataEntry(Loot).GUID));
            var ring = field.AddItem(peak.X, peak.Y, game.FindDataEntry(Loot).GUID);
            ring.Identified = true;
            Supply(hero, "Scroll_Recall");
            hero.TransferTo(GlobalVars.Layer_Wasteland, 0, 0, approach.X, approach.Y, StaticData.MapArea, true, false);
            Assert.AreSame(hero, field.FindCreature(approach.X, approach.Y));
            Assert.IsFalse(hero.CanMove(field, peak.X, peak.Y));
            return ring;
        }

        private static void Reshape(NWGameSpace game, ExtPoint peak, int terrain)
        {
            int turn = game.Player.Turn;
            Assert.IsTrue(StaticData.dbPlaces[terrain].Signs.Contains(PlaceFlags.psCanCreate));
            game.DoPlayerAction(CreatureAction.caSkillUse, (int)SkillID.Sk_Terraforming);
            Assert.AreEqual(EffectID.eid_Geology, Host.PendingTarget.EffID);
            Host.PendingTarget.Ext.SetParam(EffectParams.ep_TileID, terrain);
            Host.AnswerPlace(peak);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, game.Player.Turn);
        }

        private static void CollectAndReturn(NWGameSpace game, Item artifact, bool retreat = true)
        {
            var hero = game.Player;
            var field = hero.CurrentField;
            Assert.AreSame(field, artifact.Owner);
            Assert.IsTrue(hero.IsNear(artifact.Location));
            int direction = Directions.GetDirByCoords(hero.PosX, hero.PosY, artifact.PosX, artifact.PosY);
            Assert.IsTrue(hero.CanMove(field, artifact.PosX, artifact.PosY));
            var approach = hero.Location;
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, direction);
            QuestAcquisitionTests.Collect(hero, artifact);
            if (retreat) {
                QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.Data[direction].Opposite);
                Assert.AreEqual(approach, hero.Location);
                Assert.AreSame(hero, field.FindCreature(approach.X, approach.Y));
            }
            Assert.AreSame(artifact, hero.FindItem(artifact.Entry.Sign));
            QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, hero.FindItem("Scroll_Recall").UID);
            Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
            Assert.AreSame(artifact, hero.FindItem(artifact.Entry.Sign));
            game.SaveGame(Slot);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static void VerifyReturn(int turns, string sign = Loot, string result = null)
        {
            using var game = HarnessBootstrap.Init(Root);
            game.LoadGame(Slot);
            var hero = game.Player;
            Assert.AreEqual(turns, hero.Turn);
            Assert.AreEqual(CreatureState.Alive, hero.State);
            Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
            Assert.AreSame(hero, hero.CurrentField.FindCreature(hero.PosX, hero.PosY));
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, sign));
            Assert.IsNull(hero.FindItem("Scroll_Recall"));
            var field = game.GetField(GlobalVars.Layer_Wasteland, 0, 0);
            Assert.IsNull(field.Items.FindByCLSID(game.FindDataEntry(sign).GUID));
            if (result != null) {
                Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "PickAxe"));
                System.IO.File.WriteAllText(result, TravelKitReplay.Result(hero));
            }
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static Item Summit(NWField field)
        {
            Item artifact = null;
            for (int i = 0; i < field.Items.Count; i++) {
                Item item = field.Items[i];
                if (Array.IndexOf(LostArtifactGenerationTests.Lost, item.Entry.Sign) < 0) continue;
                Assert.IsNull(artifact);
                artifact = item;
            }
            Assert.IsNotNull(artifact);
            return artifact;
        }

        // Shop stock refreshes only outside buildings. Select the refresh
        // rolls but use actual movement, waiting, stock, debt and payment.
        private static void WaitOutside(NWGameSpace game)
        {
            var hero = game.Player;
            int start = hero.Turn;
            while (hero.CurrentField.FindBuilding(hero.PosX, hero.PosY) != null) {
                Assert.Less(hero.Turn - start, 10);
                FieldPlay.StepToShop(game, null, true);
            }
            using (new SeededEngine(1329)) QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
        }

        internal static void BuyTravelKit(NWGameSpace game, bool exportStart = false)
        {
            // Generation reseeds during the intervening cave layers.
            // Select a village with both shops and fixed Crossroads and volcano layouts.
            int index = 0;
            SeededEngine land = null;
            Host.OnProgressLabel = () => {
                int id = game.GetLayer(index++).EntryID;
                if (id == GlobalVars.Layer_Midgard || id == GlobalVars.Layer_Crossroads || id == GlobalVars.Layer_Wasteland) {
                    land?.Dispose();
                    land = new SeededEngine(id == GlobalVars.Layer_Midgard ? 10 : 106);
                }
            };
            try {
                game.InitBegin();
                Assert.AreEqual(game.LayersCount, index);
            } finally {
                Host.OnProgressLabel = null;
                land?.Dispose();
            }
            using (new SeededEngine(69)) {
                game.SelectHero("Blacksmith", "Prospector");
                game.InitEnd();
            }
            var hero = game.Player;
            Assert.AreEqual(2000, hero.Money);
            using (new SeededEngine(1)) {
                var pick = VillageShop.FindSupply(game, "PickAxe", 125);
                // Capture stock after the opening wait. Reloading earlier can change the refresh.
                if (exportStart && Environment.GetEnvironmentVariable("MIDGARD_WASTELAND_START") is string path)
                    SaveLoadScenarios.ExportMobileCheckpoint(game, path);
                VillageShop.Pay(hero, pick);
                WaitOutside(game);
            }
            using (new SeededEngine(238)) {
                VillageShop.Pay(hero, VillageShop.FindSupply(game, "Scroll_Recall", 25));
                VillageShop.Pay(hero, VillageShop.FindSupply(game, "Scroll_Blessing", 25));
                WaitOutside(game);
                using (new SeededEngine(35))
                    VillageShop.Pay(hero, VillageShop.FindSupply(game, "Scroll_Traveling", 25));
                Assert.AreEqual(62, hero.Money);
                var travel = hero.FindItem("Scroll_Traveling");
                FieldPlay.UseScrollOn(game, hero.FindItem("Scroll_Blessing"), EffectID.eid_Blessing, travel);
                Assert.AreEqual(ItemState.is_Blessed, travel.State);
            }
        }

        [Test]
        public void Blacksmith_BuysKitAndReturnsWithSummitTreasure()
        {
            SummitTrip(null);
            if (Environment.GetEnvironmentVariable("MIDGARD_WASTELAND_RESULT") is string result) {
                // The export lives in slot 9. Replay both destinations here
                // so no fixture depends on another fixture's run order.
                Assert.IsNotNull(Environment.GetEnvironmentVariable("MIDGARD_WASTELAND_START"));
                SummitTrip(result);
                RiverLandingTests.CompareBanks(result);
            }
        }

        internal static void ReplayKit(NWGameSpace game)
        {
            Host.ForwardQueuedEvents = true;
            game.LoadGame(9);
            var hero = game.Player;
            Assert.AreEqual(103, hero.Turn);
            TravelKitReplay.Shop(
                dir => QuestAcquisitionTests.Act(game, dir == Directions.DtNone ? CreatureAction.caWait : CreatureAction.caMove, dir),
                (sign, price) => {
                    int gold = hero.Money;
                    VillageShop.Pay(hero, VillageShop.FindSupply(game, sign, 0));
                    Assert.AreEqual(gold - price, hero.Money);
                });
            Assert.AreEqual(115, hero.Turn);
            Assert.AreEqual(62, hero.Money);
            var travel = hero.FindItem("Scroll_Traveling");
            FieldPlay.UseScrollOn(game, hero.FindItem("Scroll_Blessing"), EffectID.eid_Blessing, travel);
            Assert.AreEqual(ItemState.is_Blessed, travel.State);
        }

        private static void SummitTrip(string result)
        {
            using var seed = new SeededEngine(71);
            string sign;
            int turns;
            using (var game = HarnessBootstrap.Init(Root)) {
                if (result == null) BuyTravelKit(game, exportStart: true);
                else ReplayKit(game);
                var hero = game.Player;
                // The red exit can also send the hero to Muspelheim.
                using var trip = new SeededEngine(6);
                QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, hero.FindItem("Scroll_Traveling").UID);
                FieldPlay.CrossDisks(game, FieldPlay.Order, tile => tile == PlaceID.pid_cr_r);
                var field = hero.CurrentField;
                Assert.AreEqual(GlobalVars.Land_Wasteland, field.LandID);
                var artifact = Summit(field);
                sign = artifact.Entry.Sign;
                Assert.IsNull(hero.FindItem(sign));
                Console.WriteLine("Wasteland {0} on turn {1}, {2} at {3}", hero.Location, hero.Turn, sign, artifact.Location);
                QuestAcquisitionTests.WalkTo(hero, artifact.PosX - 1, artifact.PosY);
                Assert.AreEqual(PlaceID.pid_Vulcan, field.GetTile(artifact.PosX, artifact.PosY).ForeBase);
                Assert.IsFalse(hero.CanMove(field, artifact.PosX, artifact.PosY));
                game.DoPlayerAction(CreatureAction.caItemUse, hero.FindItem("PickAxe").UID);
                Host.AnswerDirection(Directions.DtEast);
                game.ProcessGameStep();
                CollectAndReturn(game, artifact, retreat: false);
                turns = hero.Turn;
            }
            VerifyReturn(turns, sign, result);
            Console.WriteLine("Returned with {0} on turn {1}", sign, turns);
        }

        [Test]
        public void Eruption_NewWorldSummitLootSurvivesLavaPickAndRecall()
        {
            using var random = new SeededEngine(60);
            string sign;
            int turns;
            using (var game = HarnessBootstrap.Init(Root)) {
                game.InitBegin();
                game.SelectHero("Viking", "Prospector");
                game.InitEnd();
                var hero = game.Player;
                var field = game.GetField(GlobalVars.Layer_Wasteland, 0, 0);
                var artifact = Summit(field);
                sign = artifact.Entry.Sign;
                var peak = artifact.Location;
                int Lava() {
                    int count = 0;
                    for (int y = 0; y < field.Height; y++)
                        for (int x = 0; x < field.Width; x++)
                            if (field.GetTile(x, y).BackBase == PlaceID.pid_Lava) count++;
                    return count;
                }

                // Advance the field directly before staging the hero's arrival.
                int before = Lava(), after = before;
                for (int i = 0; i <= field.Width * field.Height; i++) {
                    field.DoTurn();
                    int now = Lava();
                    if (after == now) break;
                    after = now;
                }
                Assert.Greater(after, before);
                Assert.AreEqual(peak, artifact.Location);
                Assert.AreSame(field, artifact.Owner);
                Assert.AreEqual(PlaceID.pid_Vulcan, field.GetTile(peak.X, peak.Y).ForeBase);
                Console.WriteLine("Summit {0} at {1} after lava grew from {2} to {3} tiles", sign, peak, before, after);

                var pick = Supply(hero, "PickAxe");
                if (hero.FindItem("Scroll_Recall") == null) Supply(hero, "Scroll_Recall");
                hero.TransferTo(GlobalVars.Layer_Wasteland, 0, 0, peak.X - 1, peak.Y, StaticData.MapArea, true, false);
                Assert.IsTrue(hero.IsNear(peak));
                Assert.IsFalse(hero.CanMove(field, peak.X, peak.Y));
                game.DoPlayerAction(CreatureAction.caItemUse, pick.UID);
                Host.AnswerDirection(Directions.DtEast);
                game.ProcessGameStep();
                // A generated neighbor can have a blocking foreground, so
                // Recall directly from the summit. Slot 8 also tests retreat.
                CollectAndReturn(game, artifact, retreat: false);
                turns = hero.Turn;
            }
            VerifyReturn(turns, sign);
        }

        [Test]
        public void Pick_RemovesVolcanoOverLavaAndAllowsReturnWithSuppliedRing()
        {
            using (new SeededEngine(58)) {
                using (var game = HarnessBootstrap.Init(Root)) {
                    var ring = Approach(game);
                    var hero = game.Player;
                    var pick = Supply(hero, "PickAxe");
                    game.DoPlayerAction(CreatureAction.caItemUse, pick.UID);
                    Assert.AreSame(pick, Host.PendingTarget.Source);
                    Host.AnswerDirection(Directions.GetDirByCoords(hero.PosX, hero.PosY, ring.PosX, ring.PosY));
                    game.ProcessGameStep();
                    Assert.AreEqual(1, hero.Turn);
                    var tile = hero.CurrentField.GetTile(ring.PosX, ring.PosY);
                    Assert.AreEqual(PlaceID.pid_Undefined, tile.ForeBase);
                    Assert.AreEqual(PlaceID.pid_Lava, tile.BackBase);
                    CollectAndReturn(game, ring);
                }
                VerifyReturn(5);
            }
        }

        [Test]
        public void TerraformingAndPhasing_ReplaceVolcanoWithTreeAndReturnWithSuppliedRing()
        {
            using (new SeededEngine(58)) {
                using (var game = HarnessBootstrap.Init(Root)) {
                    var ring = Approach(game);
                    var hero = game.Player;
                    var field = hero.CurrentField;
                    var tile = field.GetTile(ring.PosX, ring.PosY);
                    var approach = hero.Location;
                    QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, Supply(hero, "Potion_Phasing").UID);
                    Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Phase));
                    QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.GetDirByCoords(hero.PosX, hero.PosY, ring.PosX, ring.PosY));
                    Assert.AreEqual(approach, hero.Location, "Phasing alone cannot enter the volcano");
                    hero.SetSkill(SkillID.Sk_Terraforming, 1);
                    Reshape(game, ring.Location, PlaceID.pid_Floor);
                    Assert.AreEqual(PlaceID.pid_Floor, tile.BackBase);
                    Assert.AreEqual(PlaceID.pid_Vulcan, tile.ForeBase);
                    Assert.IsFalse(hero.CanMove(field, ring.PosX, ring.PosY));
                    Reshape(game, ring.Location, PlaceID.pid_Tree);
                    Assert.AreEqual(PlaceID.pid_Tree, tile.ForeBase);
                    CollectAndReturn(game, ring);
                }
                VerifyReturn(8);
            }
        }
    }
}
