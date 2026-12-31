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
    public class SeaArtifactTests
    {
        private static Gate Exit(NWField sea)
        {
            // The two links draw their sea endpoints independently. Use a
            // surviving dry vortex and verify its actual destination.
            for (int i = 0; i < sea.Features.Count; i++)
                if (sea.Features[i] is Gate gate && gate.CLSID == PlaceID.pid_Vortex &&
                    sea.GetTile(gate.PosX, gate.PosY).BackBase != PlaceID.pid_Water) return gate;
            throw new InvalidOperationException("No dry vortex in Slaeter's Sea");
        }

        private static void Reach(Player hero, ExtPoint goal, bool sail = true)
        {
            var sea = hero.CurrentField;
            int start = hero.Turn;
            while (hero.CurrentField == sea && !hero.Location.Equals(goal)) {
                Assert.Less(hero.Turn - start, 120, "Sea route to " + goal);
                int dir = FieldPlay.Search(hero.Location, sea.Width, sea.Height, FieldPlay.Order,
                    (x, y) => (x == goal.X && y == goal.Y) || (sea.FindGate(x, y) == null &&
                        (sea.GetTile(x, y).BackBase == PlaceID.pid_Water || hero.CanMove(sea, x, y))),
                    (x, y) => x == goal.X && y == goal.Y ? 0 : -1, out _);
                Assert.AreNotEqual(Directions.DtNone, dir);
                int nx = hero.PosX + Directions.Data[dir].DX, ny = hero.PosY + Directions.Data[dir].DY;
                if (sail && !hero.Sail && sea.GetTile(nx, ny).BackBase == PlaceID.pid_Water)
                    TravelTests.LaunchShip(hero.Space, dir);
                else QuestAcquisitionTests.Act(hero.Space, CreatureAction.caMove, dir);
            }
        }

        private static void CheckReturn(NWGameSpace game, string sign, int layer, ExtPoint destination)
        {
            var hero = game.Player;
            Assert.AreSame(game.GetField(layer, destination.X, destination.Y), hero.CurrentField);
            Assert.AreEqual(CreatureState.Alive, hero.State);
            Assert.IsFalse(hero.Sail);
            var sea = game.GetField(GlobalVars.Layer_Midgard, 5, 7);
            foreach (string name in new[] { "Skidbladnir", sign }) {
                Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, name));
                Assert.AreSame(hero, hero.FindItem(name).Owner);
                Assert.IsNull(sea.Items.FindByCLSID(hero.FindItem(name).CLSID));
            }
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static void TrySwimmingPickup(NWGameSpace game, Item artifact)
        {
            var hero = game.Player;
            var sea = hero.CurrentField;
            var site = artifact.Location.Clone();
            Reach(hero, site, sail: false);
            Assert.IsTrue(hero.InWater);
            Assert.IsFalse(hero.Sail);
            Assert.IsTrue(hero.CanTake(artifact, false), "Not a weight limit");
            var messages = ((TestHost)GlobalVars.nwrHost).Messages;
            messages.Clear();
            QuestAcquisitionTests.Act(game, CreatureAction.caItemPickup, artifact.UID);
            CollectionAssert.Contains(messages, BaseLocale.GetStr(RS.rs_ItIsTooDeepHere));
            Assert.AreSame(sea, artifact.Owner);
            Assert.AreEqual(site, artifact.Location);
            Assert.IsNull(hero.FindItem(artifact.Entry.Sign));
            foreach (var dir in FieldPlay.Order) {
                int x = site.X + Directions.Data[dir].DX, y = site.Y + Directions.Data[dir].DY;
                if (sea.IsValid(x, y) && sea.FindGate(x, y) == null && hero.CanMove(sea, x, y)) {
                    QuestAcquisitionTests.Act(game, CreatureAction.caMove, dir);
                    break;
                }
            }
            Assert.AreNotEqual(site, hero.Location);
        }

        [Test]
        public void GeneratedSea_SwimmingReachesLootAndSailingAllowsPickup() => Extract(swim: true);

        [Test]
        public void GeneratedSea_SailToArtifactAndExitWithShipAfterReload() => Extract(swim: false);

        private static void Extract(bool swim)
        {
            string sign;
            int layer;
            ExtPoint destination;
            using (new SeededEngine(60))
            using (var game = HarnessBootstrap.Init(AppDomain.CurrentDomain.BaseDirectory)) {
                game.InitBegin();
                game.SelectHero("Viking", "Sailor");
                game.InitEnd();
                var hero = game.Player;
                if (swim) {
                    // Stage the fortress journey and lesson roll. Read the generated scroll.
                    hero.TransferTo(GlobalVars.Layer_GodsFortress, 0, 0, 40, 11, StaticData.MapArea, true, false);
                    Assert.AreEqual(0, hero.GetAbility(AbilityID.Ab_Swimming));
                    GuideProgressionTests.ReadFortressKnowledge(game, lessonSeed: 7);
                    Assert.AreEqual(1, hero.GetAbility(AbilityID.Ab_Swimming));
                }
                var sea = game.GetField(GlobalVars.Layer_Midgard, 5, 7);
                var ship = (Item)sea.Items.FindByCLSID(GlobalVars.iid_Skidbladnir);
                Assert.IsNotNull(ship);
                Assert.AreEqual(2, sea.Items.Count);
                var artifact = sea.Items[sea.Items[0] == ship ? 1 : 0];
                sign = artifact.Entry.Sign;
                CollectionAssert.Contains(LostArtifactGenerationTests.Lost, sign);
                Assert.AreEqual(PlaceID.pid_Water, sea.GetTile(artifact.PosX, artifact.PosY).BackBase);
                Assert.IsNull(hero.FindItem(sign));
                Assert.IsNull(hero.FindItem("Skidbladnir"));
                var gate = Exit(sea);
                layer = gate.TargetLayer;
                destination = gate.TargetField.Clone();
                Console.WriteLine("Sea {0} at {1}, exit {2}", sign, artifact.Location, gate.Location);

                // Stage the approach and remove NPC interference only. Keep both
                // generated items, the water, the islands and the generated exits.
                TestWorld.ClearCreatures(sea);
                hero.TransferTo(GlobalVars.Layer_Midgard, 5, 7, ship.PosX, ship.PosY, StaticData.MapArea, true, false);
                hero.AddEffect(EffectID.eid_TimeStop, ItemState.is_Normal, EffectAction.ea_Persistent, 250, "");
                QuestAcquisitionTests.Collect(hero, ship);
                if (swim) TrySwimmingPickup(game, artifact);
                Reach(hero, artifact.Location);
                Assert.AreEqual(artifact.Location, hero.Location);
                Assert.IsFalse(hero.InWater);
                Assert.IsTrue(hero.Sail);
                QuestAcquisitionTests.Collect(hero, artifact);
                Reach(hero, gate.Location);
                Assert.AreNotSame(sea, hero.CurrentField);
                CheckReturn(game, sign, layer, destination);
                Console.WriteLine("Reached {0} with {1} and ship on turn {2}", hero.CurrentField.LandEntry.Sign, sign, hero.Turn);
                game.SaveGame(SaveLoadScenarios.TestSlot);
            }
            using (var game = TravelTests.Load()) CheckReturn(game, sign, layer, destination);
        }
    }
}
