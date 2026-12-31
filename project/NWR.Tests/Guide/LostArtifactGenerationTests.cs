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
    // LOST-04, printed pp. 60–61. Characterize the current remake before
    // introducing the guide's rule of four distinct artifacts in four lands.
    [TestFixture]
    public class LostArtifactGenerationTests
    {
        private static readonly string[] Lost = {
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

        private static void CheckWorld(NWGameSpace game, int seed)
        {
            var lost = new List<string>();
            int crypt = 0, wasteland = 0, sea = 0, muspelheim = 0;
            bool arm = false, ship = false;
            for (int i = 0; i < game.LayersCount; i++) {
                var layer = game.GetLayer(i);
                for (int y = 0; y < layer.H; y++) {
                    for (int x = 0; x < layer.W; x++) {
                        var field = layer.GetField(x, y);
                        int stacks = 0;
                        foreach (var item in Inventory(field)) {
                            stacks++;
                            if (item.CLSID == GlobalVars.iid_DwarvenArm && item.Owner is NWCreature owner &&
                                    owner.CLSID == GlobalVars.cid_Eitri) arm = true;
                            if (item.CLSID == GlobalVars.iid_Skidbladnir && field.LandID == GlobalVars.Land_SlaeterSea) ship = true;
                            if (Array.IndexOf(Lost, item.Entry.Sign) >= 0)
                                lost.Add($"{item.Entry.Sign} x{item.Count} in {field.LandEntry.Sign} ({x},{y})");
                        }
                        if (field.LandID == GlobalVars.Land_Crypt) crypt++;
                        else if (field.LandID == GlobalVars.Land_Wasteland) {
                            wasteland++;
                        } else if (field.LandID == GlobalVars.Land_SlaeterSea) sea++;
                        else if (field.LandID == GlobalVars.Land_Muspelheim) muspelheim++;
                        else continue;
                        Console.WriteLine("Start {0} {1} ({2},{3}) ground stacks {4}, total stacks {5}",
                            seed, field.LandEntry.Sign, x, y, field.Items.Count, stacks);
                    }
                }
            }
            // Controls exercise loose and creature-owned artifacts through the same scan.
            Assert.IsTrue(ship, "Skidbladnir on Slaeter's Sea");
            Assert.IsTrue(arm, "Eitri carrying the Dwarven Arm");
            Assert.AreEqual(3, crypt);
            Assert.AreEqual(1, wasteland);
            Assert.AreEqual(1, sea);
            // The ocarina description calls Muspelheim "chaos" on the return trip.
            Assert.Greater(muspelheim, 0);
            Assert.IsEmpty(lost, string.Join(", ", lost));
        }

        [Test]
        public void NewWorld_SevenLostArtifactsAbsentFromGroundAndInventories()
        {
            // InitBegin runs all layers and the inter-field placement pass.
            // Some builders reseed BSLib, so these are independent samples,
            // not a promise of identical terrain for the same initial seed.
            foreach (int seed in new[] { 60, 61, 62 }) {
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
                    CheckWorld(game, seed);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }
    }
}
