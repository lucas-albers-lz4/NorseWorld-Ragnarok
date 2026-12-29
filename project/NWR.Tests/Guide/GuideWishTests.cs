using System;
using NUnit.Framework;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

namespace NWR.Tests.Guide
{
    // Controlled interactions from the Strategy Guide. Start with the village
    // fixture and supply the named items. Finding them is a separate route.
    [TestFixture]
    public class GuideWishTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

        private static NWGameSpace Start(bool fresh = true)
        {
            var game = HarnessBootstrap.Init(Root);
            if (fresh) SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            game.LoadGame(Slot);
            LogAssert.RequireLogMarkers(HarnessBootstrap.LogPath, "playerLoad(): ok",
                "terrainsLoad(): ok", "journalLoad(): ok");
            return game;
        }

        private static Item Supply(Player hero, string sign, ItemState state = ItemState.is_Normal)
        {
            var item = TestWorld.SpawnItem(hero, sign, 1, true);
            Assert.IsNotNull(item, sign);
            item.State = state;
            return item;
        }

        private static int Count(Player hero, string sign)
        {
            int n = 0;
            for (int i = 0; i < hero.Items.Count; ++i) {
                var item = hero.Items[i];
                if (item.Entry.Sign == sign) n += item.Count;
            }
            return n;
        }

        private static void Wish(Player hero, Item wand, string text)
        {
            var host = (TestHost)GlobalVars.nwrHost;
            Assert.IsNull(host.PendingInput);
            int charges = wand.Bonus;
            hero.UseItem(wand, null);
            Assert.IsNotNull(host.PendingInput);
            host.Answer(text);
            Assert.IsNull(host.PendingInput);
            Assert.AreEqual(charges - 1, wand.Bonus, text);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        // Printed pp. 18, 23, 36–38, 60. Use the remake's English names.
        [Test]
        public void LostArtifacts_WishesGiveOnlySubstitutesAcrossReload()
        {
            string[,] items = {
                { "Amulet_Ethereality", "Amulet_Eternal_Life" },
                { "Amulet_Might", "Amulet_Eternal_Life" },
                { "BlazingCape", "GoldenTogs" }, { "CrystalGloves", "GoldenTogs" },
                { "KnowledgeHelm", "ChinStrap" }, { "NorseBoots", "GoldenTogs" },
                { "WarVest", "GoldenTogs" }
            };
            using (new SeededEngine(60)) {
                using (var game = Start()) {
                    var hero = game.Player;
                    var wand = Supply(hero, "Wand_Wishing");
                    wand.Bonus = 9;
                    for (int i = 0; i < items.GetLength(0); ++i) {
                        string sign = items[i, 0], replacement = items[i, 1];
                        int before = Count(hero, replacement);
                        Wish(hero, wand, game.FindDataEntry(sign).Name);
                        Assert.AreEqual(0, Count(hero, sign), sign);
                        Assert.AreEqual(before + 1, Count(hero, replacement), sign);
                    }
                    // A valid non-artifact must still use the ordinary wish path.
                    Wish(hero, wand, "ring of invisibility");
                    Assert.AreEqual(1, Count(hero, "Ring_Invisibility"));
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = Start(false)) {
                    var hero = game.Player;
                    for (int i = 0; i < items.GetLength(0); ++i)
                        Assert.AreEqual(0, Count(hero, items[i, 0]), items[i, 0]);
                    Assert.AreEqual(2, Count(hero, "Amulet_Eternal_Life"));
                    Assert.AreEqual(4, Count(hero, "GoldenTogs"));
                    Assert.AreEqual(1, Count(hero, "ChinStrap"));
                    Assert.AreEqual(1, Count(hero, "Ring_Invisibility"));
                    Assert.AreEqual(1, hero.FindItem("Wand_Wishing").Bonus);
                }
            }
        }

        [Test]
        public void WishQuantity_UsesTheEntireStackableItemName()
        {
            using (var game = Start()) {
                var hero = game.Player;
                var wand = Supply(hero, "Wand_Wishing");
                wand.Bonus = 10;
                int before = Count(hero, "GreenLump");
                Wish(hero, wand, "3 green lump");
                Assert.AreEqual(before + 3, Count(hero, "GreenLump"));
                int items = hero.Items.Count;
                foreach (string invalid in new[] {
                    "3 green unknown", "0 green lump", "65536 green lump", "3", " ",
                    "2 ring of invisibility"
                }) {
                    Wish(hero, wand, invalid);
                    Assert.AreEqual(items, hero.Items.Count, invalid);
                }
                Assert.AreEqual(before + 3, Count(hero, "GreenLump"));
            }
        }
    }
}
