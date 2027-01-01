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
        private static Item Treasure(NWField sea, out Item ship)
        {
            ship = (Item)sea.Items.FindByCLSID(GlobalVars.iid_Skidbladnir);
            Assert.IsNotNull(ship);
            Assert.AreEqual(2, sea.Items.Count);
            var artifact = sea.Items[sea.Items[0] == ship ? 1 : 0];
            CollectionAssert.Contains(LostArtifactGenerationTests.Lost, artifact.Entry.Sign);
            Assert.AreEqual(PlaceID.pid_Water, sea.GetTile(artifact.PosX, artifact.PosY).BackBase);
            return artifact;
        }

        [Test]
        public void Blacksmith_WalksToForestVortexAndBringsShipAndArtifactHome() => Voyage(linkSeed: 1, gateX: 5);

        [Test]
        public void Blacksmith_LandsOnAnotherIslandAndReturnsToForestWithoutShip() => Voyage(linkSeed: 2, gateX: 42);

        private static void Generate(int linkSeed)
        {
            using var game = HarnessBootstrap.Init(AppDomain.CurrentDomain.BaseDirectory);
            // Cave builders reseed the RNG. Resume deterministic generation
            // before linking the forest to the ship's island or a separate one.
            var host = (TestHost)GlobalVars.nwrHost;
            host.ForwardQueuedEvents = true;
            int labels = 0;
            SeededEngine links = null;
            host.OnProgressLabel = () => {
                if (++labels == game.LayersCount) links = new SeededEngine(linkSeed);
            };
            try {
                game.InitBegin();
                Assert.IsNotNull(links);
            } finally {
                host.OnProgressLabel = null;
                links?.Dispose();
            }
            using (new SeededEngine(69)) {
                game.SelectHero("Blacksmith", "Sailor");
                game.InitEnd();
            }
            game.SaveGame(9);
            string export = linkSeed == 1 ? "MIDGARD_SEA_START" : "MIDGARD_SEA_RETREAT_START";
            if (Environment.GetEnvironmentVariable(export) is string path)
                SaveLoadScenarios.ExportMobileSlot(9, path);
        }

        private static void Voyage(int linkSeed, int gateX)
        {
            using (new SeededEngine(71)) Generate(linkSeed);
            // Cave generation replaces the RNG. Start loading the checkpoint
            // with the same fresh stream as the independent touch replay.
            using var replay = new SeededEngine(71);
            using var game = HarnessBootstrap.Init(AppDomain.CurrentDomain.BaseDirectory);
            ((TestHost)GlobalVars.nwrHost).ForwardQueuedEvents = true;
            game.LoadGame(9);
            var hero = game.Player;
            var village = hero.CurrentField.Coords.Clone();
            using (new SeededEngine(11)) {
                var ring = hero.FindItem("Ring_SoulTrapping");
                if (ring.InUse) VillageShop.Equip(game, ring, false);
                VillageShop.Pay(hero, VillageShop.FindSupply(game, "Ring_Invisibility", 475));
                VillageShop.Equip(game, hero.FindItem("Ring_Invisibility"), true);
            }
            Assert.AreEqual(1160, hero.Money);
            Assert.IsNull(hero.FindItem("Skidbladnir"));
            Assert.AreEqual(0, hero.GetAbility(AbilityID.Ab_Swimming));

            using var route = new SeededEngine(105);
            var forest = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
            var sea = game.GetField(GlobalVars.Layer_Midgard, 5, 7);
            // Identify the generated treasure before combat can add floor drops.
            var relic = Treasure(sea, out var ship);
            string sign = relic.Entry.Sign;
            Assert.IsNull(hero.FindItem(sign));
            var gate = forest.FindGate(gateX, 14);
            Assert.IsNotNull(gate);
            var landing = gate.TargetPos.Clone();
            var origin = forest.Coords.Clone();
            Assert.AreEqual(PlaceID.pid_Vortex, gate.CLSID);
            Assert.AreEqual(sea.Coords, gate.TargetField);
            OdinRoute.Walk(hero, forest.GetLayerTileCoords(gateX - 1, 14), askPassage: true);
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtEast);
            Assert.AreSame(sea, hero.CurrentField);
            Assert.AreEqual(gate.TargetPos, hero.Location);
            if (linkSeed == 2) {
                RetreatFromIsland(game, ship, sign, gate.Location.Clone());
                return;
            }
            QuestAcquisitionTests.WalkTo(hero, ship.PosX, ship.PosY);
            QuestAcquisitionTests.Collect(hero, ship);
            Reach(hero, relic.Location);
            Assert.IsTrue(hero.Sail);
            QuestAcquisitionTests.Collect(hero, relic);
            int sailing = hero.Turn;
            game.SaveGame(SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            hero = game.Player;
            Assert.AreEqual(sailing, hero.Turn);
            Assert.IsTrue(hero.Sail);
            Assert.IsFalse(game.TimeStop);
            Reach(hero, landing);
            CheckReturn(game, sign, GlobalVars.Layer_Midgard, origin);
            var home = game.GetField(GlobalVars.Layer_Midgard, village.X, village.Y);
            // Synchronize rolls at the village boundary before residents move.
            var approach = game.GetField(GlobalVars.Layer_Midgard, village.X, village.Y + 1);
            OdinRoute.Walk(hero, approach.GetLayerTileCoords(70, 0), askPassage: true);
            using var homeward = new SeededEngine(63);
            OdinRoute.Walk(hero, home.GetLayerTileCoords(57, 12), askPassage: true);
            game.SaveGame(SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            CheckReturn(game, sign, GlobalVars.Layer_Midgard, village);
            hero = game.Player;
            if (Environment.GetEnvironmentVariable("MIDGARD_SEA_RESULT") is string result)
                System.IO.File.WriteAllText(result, $"{sign} {sailing} {hero.Turn} {hero.Money}");
            Console.WriteLine("Collected {0} afloat on turn {1}, back in the village on turn {2}", sign, sailing, game.Player.Turn);
        }

        private static void RetreatFromIsland(NWGameSpace game, Item ship, string sign, ExtPoint forestGate)
        {
            var hero = game.Player;
            var sea = hero.CurrentField;
            var landing = hero.Location.Clone();
            Assert.AreEqual(new ExtPoint(4, 7), landing);
            Assert.AreEqual(new ExtPoint(26, 6), ship.Location);
            Assert.AreSame(sea, ship.Owner);
            Assert.IsFalse(hero.InWater);
            Assert.IsFalse(hero.Sail);
            Assert.IsFalse(game.TimeStop);
            // Ignore occupants so even an empty island would not offer a walking route.
            Assert.AreEqual(Directions.DtNone, FieldPlay.Search(landing, sea.Width, sea.Height,
                FieldPlay.Order, (x, y) => hero.CanMove(sea, x, y),
                (x, y) => ship.Location.Equals(x, y) ? 0 : -1, out _));

            int arrived = hero.Turn;
            game.SaveGame(SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            Assert.AreSame(sea, hero.CurrentField);
            Assert.AreEqual(landing, hero.Location);
            Assert.AreEqual(arrived, hero.Turn);
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtEast);
            Assert.AreEqual(new ExtPoint(5, 7), hero.Location);
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtWest);
            game.SaveGame(SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            Assert.AreSame(game.GetField(GlobalVars.Layer_Midgard, 4, 4), hero.CurrentField);
            Assert.AreEqual(forestGate, hero.Location);
            Assert.AreEqual(arrived + 2, hero.Turn);
            Assert.IsTrue(hero.FindItem("Ring_Invisibility").InUse);
            Assert.IsNull(hero.FindItem("Skidbladnir"));
            Assert.IsNull(hero.FindItem(sign));
            Assert.IsNotNull(sea.Items.FindByCLSID(GlobalVars.iid_Skidbladnir));
            Assert.IsNotNull(sea.Items.FindByCLSID(game.FindDataEntry(sign).GUID));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            if (Environment.GetEnvironmentVariable("MIDGARD_SEA_RETREAT_RESULT") is string result)
                System.IO.File.WriteAllText(result, $"{sign} {arrived} {hero.Turn} {hero.Money}");
            Console.WriteLine("Landed on separate island on turn {0}, returned to forest on {1}", arrived, hero.Turn);
        }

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
                var artifact = Treasure(sea, out var ship);
                sign = artifact.Entry.Sign;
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
