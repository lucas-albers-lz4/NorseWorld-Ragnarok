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
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    // LAND-10, printed pp. 60–61. Stage the approach and an ordinary ring
    // on the generated volcano. Artifact distribution is a separate question.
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

        private static void CollectAndReturn(NWGameSpace game, Item ring)
        {
            var hero = game.Player;
            var field = hero.CurrentField;
            Assert.AreSame(field, ring.Owner);
            Assert.IsTrue(hero.IsNear(ring.Location));
            int direction = Directions.GetDirByCoords(hero.PosX, hero.PosY, ring.PosX, ring.PosY);
            Assert.IsTrue(hero.CanMove(field, ring.PosX, ring.PosY));
            var approach = hero.Location;
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, direction);
            QuestAcquisitionTests.Collect(hero, ring);
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.Data[direction].Opposite);
            Assert.AreEqual(approach, hero.Location);
            Assert.AreSame(hero, field.FindCreature(approach.X, approach.Y));
            Assert.AreSame(ring, hero.FindItem(Loot));
            QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, hero.FindItem("Scroll_Recall").UID);
            Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
            Assert.AreSame(ring, hero.FindItem(Loot));
            game.SaveGame(Slot);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static void VerifyReturn(int turns)
        {
            using var game = HarnessBootstrap.Init(Root);
            game.LoadGame(Slot);
            var hero = game.Player;
            Assert.AreEqual(turns, hero.Turn);
            Assert.AreEqual(CreatureState.Alive, hero.State);
            Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
            Assert.AreSame(hero, hero.CurrentField.FindCreature(hero.PosX, hero.PosY));
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, Loot));
            Assert.IsNull(hero.FindItem("Scroll_Recall"));
            var field = game.GetField(GlobalVars.Layer_Wasteland, 0, 0);
            Assert.IsNull(field.Items.FindByCLSID(game.FindDataEntry(Loot).GUID));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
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
