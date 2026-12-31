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
    [TestFixture]
    public class SlaeterSeaTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private const string Ship = "Skidbladnir";

        // LAND-11. The slot 8 sea, gates and ship are original. Stage the
        // approach to the forest vortex, freeze NPCs with a supplied scroll,
        // and grant either Swimming or Terraforming for the two water tiles.
        [Test]
        public void SlaeterSea_SwimAndSailOrTerraform_ReturnWithShipAtCapacity()
        {
            Cross(true);
            Cross(false);
        }

        private static void Step(NWGameSpace game, int x, int y)
        {
            var hero = game.Player;
            Assert.AreEqual(1, Math.Max(Math.Abs(x - hero.PosX), Math.Abs(y - hero.PosY)));
            QuestAcquisitionTests.Act(game, CreatureAction.caMove,
                Directions.GetDirByCoords(hero.PosX, hero.PosY, x, y));
            Assert.AreEqual(new ExtPoint(x, y), hero.Location);
        }

        private static void CrossWaterTile(NWGameSpace game, int x, int y, bool swim)
        {
            var hero = game.Player;
            var field = hero.CurrentField;
            Assert.AreEqual(PlaceID.pid_Water, field.GetTile(x, y).BackBase);
            if (!swim) {
                Assert.IsFalse(hero.CanMove(field, x, y));
                int turn = hero.Turn;
                game.DoPlayerAction(CreatureAction.caSkillUse, (int)SkillID.Sk_Terraforming);
                var host = (TestHost)GlobalVars.nwrHost;
                Assert.AreEqual(EffectID.eid_Geology, host.PendingTarget.EffID);
                host.PendingTarget.Ext.SetParam(EffectParams.ep_TileID, PlaceID.pid_Grass);
                host.AnswerPlace(new ExtPoint(x, y));
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.AreEqual(PlaceID.pid_Grass, field.GetTile(x, y).BackBase);
            }
            Assert.IsTrue(hero.CanMove(field, x, y));
            Step(game, x, y);
            Assert.AreEqual(swim, hero.InWater);
            Assert.IsFalse(hero.Sail);
        }

        private static void CheckEscape(NWGameSpace game, bool swim)
        {
            var hero = game.Player;
            Assert.AreSame(game.GetField(GlobalVars.Layer_Midgard, 4, 4), hero.CurrentField);
            Assert.AreEqual(new ExtPoint(74, 3), hero.Location);
            Assert.AreEqual(CreatureState.Alive, hero.State);
            Assert.IsFalse(hero.Sail);
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, Ship));
            Assert.AreEqual(80f, hero.TotalWeight);
            Assert.AreEqual(hero.MaxItemsWeight, hero.TotalWeight);
            var sea = game.GetField(GlobalVars.Layer_Midgard, 5, 7);
            Assert.IsNull(sea.Items.FindByCLSID(GlobalVars.iid_Skidbladnir));
            int ground = swim ? PlaceID.pid_Water : PlaceID.pid_Grass;
            Assert.AreEqual(ground, sea.GetTile(22, 9).BackBase);
            Assert.AreEqual(ground, sea.GetTile(23, 8).BackBase);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static void Cross(bool swim)
        {
            using (new SeededEngine(56)) {
                SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    var forest = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
                    var sea = game.GetField(GlobalVars.Layer_Midgard, 5, 7);
                    Assert.AreEqual(GlobalVars.Land_SlaeterSea, sea.LandID);
                    var ship = (Item)sea.Items.FindByCLSID(GlobalVars.iid_Skidbladnir);
                    Assert.AreEqual(1, sea.Items.Count);
                    Assert.IsTrue(ship.Unique);
                    Assert.AreEqual(new ExtPoint(26, 6), ship.Location);
                    Assert.IsNull(hero.FindItem(Ship));
                    foreach (var dir in FieldPlay.Order) {
                        int x = 74 + Directions.Data[dir].DX, y = 3 + Directions.Data[dir].DY;
                        if (!hero.CanMove(forest, x, y) || forest.IsTrap(x, y) || forest.FindCreature(x, y) != null) continue;
                        hero.TransferTo(GlobalVars.Layer_Midgard, 4, 4, x, y, StaticData.MapArea, true, false);
                        break;
                    }
                    Assert.AreSame(forest, hero.CurrentField);
                    var stop = TestWorld.SpawnItem(hero, "Scroll_TimeStop", 1, true);
                    stop.State = ItemState.is_Blessed;
                    QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, stop.UID);
                    QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.GetDirByCoords(hero.PosX, hero.PosY, 74, 3));
                    Assert.AreSame(sea, hero.CurrentField);
                    Assert.AreEqual(new ExtPoint(21, 13), hero.Location);
                    Assert.IsTrue(hero.GetStep(ship.Location).IsEmpty);
                    for (int y = 12; y >= 10; y--) Step(game, 21, y);
                    Assert.IsFalse(hero.CanMove(sea, 22, 9));
                    if (swim) hero.SetAbility(AbilityID.Ab_Swimming, 100);
                    else hero.SetSkill(SkillID.Sk_Terraforming, 1);
                    CrossWaterTile(game, 22, 9, swim);
                    CrossWaterTile(game, 23, 8, swim);
                    Step(game, 24, 7);
                    Step(game, 25, 6);
                    Step(game, 26, 6);
                    Assert.IsFalse(hero.InWater);

                    // Lower capacity to 80 and add one unit of ballast.
                    hero.Strength = 4;
                    var vial = TestWorld.SpawnItem(hero, "Vial", 1, true);
                    Assert.AreEqual(81f, hero.TotalWeight + ship.Weight);
                    Assert.IsFalse(hero.CanTake(ship, false));
                    QuestAcquisitionTests.Act(game, CreatureAction.caItemDrop, vial.UID);
                    Assert.AreEqual(hero.MaxItemsWeight, hero.TotalWeight + ship.Weight);
                    QuestAcquisitionTests.Collect(hero, ship);
                    Step(game, 25, 6);
                    Step(game, 24, 7);
                    if (swim) {
                        // Withdraw the test ability to isolate the recovered ship.
                        hero.SetAbility(AbilityID.Ab_Swimming, 0);
                        Assert.IsFalse(hero.CanMove(sea, 23, 8));
                        TravelTests.LaunchShip(game, Directions.DtSouthWest);
                        Assert.AreEqual(new ExtPoint(23, 8), hero.Location);
                    } else Step(game, 23, 8);
                    Step(game, 22, 9);
                    Assert.AreEqual(swim, hero.Sail);
                    Step(game, 21, 10);
                    Assert.IsFalse(hero.Sail);
                    Step(game, 21, 11);
                    Step(game, 21, 12);
                    QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtSouth);
                    Assert.IsTrue(game.TimeStop);
                    CheckEscape(game, swim);
                    Console.WriteLine("Sea return via {0} on turn {1}, load {2}/{3}",
                        swim ? "swimming and sailing" : "terraforming", hero.Turn, hero.TotalWeight, hero.MaxItemsWeight);
                    game.SaveGame(Slot);
                }
                using (var game = TravelTests.Load()) CheckEscape(game, swim);
            }
        }
    }
}
