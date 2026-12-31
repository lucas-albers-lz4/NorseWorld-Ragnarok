using System;
using System.Collections.Generic;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Database;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Universe;

namespace NWR.Tests.Guide
{
    // LOST-04, printed pp. 60–61.
    // One lost artifact per land, drawn without replacement.
    [TestFixture]
    public class LostArtifactGenerationTests
    {
        internal static readonly string[] Lost = {
            "Amulet_Ethereality", "Amulet_Might", "BlazingCape", "CrystalGloves",
            "KnowledgeHelm", "NorseBoots", "WarVest"
        };

        private static IEnumerable<Item> Inventory(Item item)
        {
            yield return item;
            if (!item.Container) yield break;
            for (int i = 0; i < item.Contents.Count; i++) {
                if (item.Contents[i] is Item child) {
                    foreach (var inside in Inventory(child)) yield return inside;
                } else if (item.Contents[i] is NWCreature occupant) {
                    foreach (var carried in Inventory(occupant.Items)) yield return carried;
                }
            }
        }

        private static IEnumerable<Item> Inventory(ItemsList items)
        {
            for (int i = 0; i < items.Count; i++)
                foreach (var item in Inventory(items[i])) yield return item;
        }

        private static IEnumerable<Item> Inventory(NWField field)
        {
            foreach (var item in Inventory(field.Items)) yield return item;
            for (int i = 0; i < field.Creatures.Count; i++)
                foreach (var item in Inventory(field.Creatures[i].Items)) yield return item;
        }

        // After a visit an artifact may be carried, equipped or packed.
        // Count every occurrence, including extra copies in a single stack.
        internal static HashSet<string> CheckSelection(NWGameSpace game)
        {
            var signs = new HashSet<string>();
            for (int i = 0; i < game.LayersCount; i++) {
                var layer = game.GetLayer(i);
                for (int y = 0; y < layer.H; y++)
                    for (int x = 0; x < layer.W; x++)
                        foreach (var item in Inventory(layer.GetField(x, y))) {
                            if (Array.IndexOf(Lost, item.Entry.Sign) < 0) continue;
                            Assert.AreEqual(1, item.Count, item.Entry.Sign);
                            Assert.IsTrue(signs.Add(item.Entry.Sign), "Duplicate " + item.Entry.Sign);
                        }
            }
            Assert.AreEqual(4, signs.Count);
            return signs;
        }

        private static void CheckSite(NWField field, Item item)
        {
            Assert.AreSame(field, item.Owner, item.Entry.Sign);
            Assert.AreEqual(1, item.Count, item.Entry.Sign);
            int x = item.PosX, y = item.PosY;
            Assert.IsNull(field.FindGate(x, y), item.Entry.Sign);
            var tile = field.GetTile(x, y);
            if (field.LandID == GlobalVars.Land_Wasteland) {
                Assert.AreEqual(PlaceID.pid_Vulcan, tile.ForeBase);
                return;
            }
            Assert.AreEqual(PlaceID.pid_Undefined, tile.ForeBase);
            Assert.IsNull(field.FindCreature(x, y));
            Assert.AreSame(item, field.FindItem(x, y));
            if (field.LandID == GlobalVars.Land_SlaeterSea) Assert.AreEqual(PlaceID.pid_Water, tile.BackBase);
            if (field.LandID == GlobalVars.Land_Crypt) Assert.AreEqual(PlaceID.pid_DungeonFloor, tile.BackBase);
            if (field.LandID == GlobalVars.Land_Muspelheim)
                Assert.IsTrue(tile.BackBase == PlaceID.pid_Grass || tile.BackBase == PlaceID.pid_Ground);
        }

        private static List<string> CheckWorld(NWGameSpace game)
        {
            var sites = new List<string>();
            var signs = new HashSet<string>();
            var lands = new HashSet<int> { GlobalVars.Land_Crypt, GlobalVars.Land_Wasteland,
                GlobalVars.Land_SlaeterSea, GlobalVars.Land_Muspelheim };
            int arms = 0, ships = 0;
            for (int i = 0; i < game.LayersCount; i++) {
                var layer = game.GetLayer(i);
                for (int y = 0; y < layer.H; y++) {
                    for (int x = 0; x < layer.W; x++) {
                        var field = layer.GetField(x, y);
                        foreach (var item in Inventory(field)) {
                            if (item.CLSID == GlobalVars.iid_DwarvenArm && item.Owner is NWCreature owner &&
                                    owner.CLSID == GlobalVars.cid_Eitri) arms += item.Count;
                            if (item.CLSID == GlobalVars.iid_Skidbladnir && field.LandID == GlobalVars.Land_SlaeterSea) {
                                Assert.AreSame(field, item.Owner);
                                Assert.IsTrue(item.Location.Equals(26, 6));
                                ships += item.Count;
                            }
                            if (Array.IndexOf(Lost, item.Entry.Sign) < 0) continue;
                            Assert.IsTrue(signs.Add(item.Entry.Sign), "Duplicate " + item.Entry.Sign);
                            Assert.IsTrue(lands.Remove(field.LandID), "Unexpected site in " + field.LandEntry.Sign);
                            CheckSite(field, item);
                            sites.Add($"{item.Entry.Sign} in {field.LandEntry.Sign} ({x},{y}) {item.Location}");
                        }
                    }
                }
            }
            Assert.AreEqual(1, ships, "Skidbladnir on Slaeter's Sea");
            Assert.AreEqual(1, arms, "Eitri carrying the Dwarven Arm");
            Assert.IsEmpty(lands, string.Join(", ", sites));
            return sites;
        }

        [Test]
        public void NewWorld_FourDistinctLostArtifactsKeepTheirSitesAfterReload()
        {
            // InitBegin runs all layers and the inter-field placement pass.
            // Some builders reseed BSLib, so these are independent samples,
            // not a promise of identical terrain for the same initial seed.
            foreach (int seed in new[] { 60, 61, 62 }) {
                List<string> sites;
                using (new SeededEngine(seed))
                using (var game = HarnessBootstrap.Init(AppDomain.CurrentDomain.BaseDirectory)) {
                    game.InitBegin();
                    game.SelectHero("Viking", "Surveyor");
                    game.InitEnd();
                    foreach (var sign in Lost) {
                        var entry = (ItemEntry)game.FindDataEntry(sign);
                        Assert.IsNotNull(entry, sign);
                        Assert.AreEqual(0, entry.Frequency, sign);
                        bool unique = sign == "CrystalGloves" || sign == "KnowledgeHelm" || sign == "NorseBoots";
                        Assert.AreEqual(unique, entry.Unique, sign);
                    }
                    sites = CheckWorld(game);
                    Console.WriteLine("Start {0}: {1}", seed, string.Join(", ", sites));
                    game.SaveGame(SaveLoadScenarios.TestSlot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var loaded = TravelTests.Load()) {
                    CollectionAssert.AreEquivalent(sites, CheckWorld(loaded));
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }
    }
}
