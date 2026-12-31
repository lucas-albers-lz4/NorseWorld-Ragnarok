using System;
using NUnit.Framework;
using NWR.Database;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using ZRLib.Core;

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

        internal static void Wish(Player hero, Item wand, string text, bool spendTurn = false)
        {
            var host = (TestHost)GlobalVars.nwrHost;
            Assert.IsNull(host.PendingInput);
            int charges = wand.Bonus;
            int turn = hero.Turn;
            if (spendTurn) {
                hero.Space.DoPlayerAction(CreatureAction.caItemUse, wand.UID);
                hero.Space.ProcessGameStep();
            } else {
                hero.UseItem(wand, null);
            }
            Assert.IsNotNull(host.PendingInput);
            host.Answer(text);
            Assert.IsNull(host.PendingInput);
            Assert.AreEqual(charges - 1, wand.Bonus, text);
            if (spendTurn) Assert.AreEqual(turn + 1, hero.Turn, text);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        // G16. A paper funnel exists even though there is no folding skill.
        // Try the actual shoot command after trying to wield it with empty hands.
        [Test]
        public void WishedPaperFunnel_DropAndAttemptedThrowLeaveOneInertTool()
        {
            const string sign = "PaperFunnel";
            using (new SeededEngine(44)) {
                int turn;
                using (var game = Start()) {
                    var hero = game.Player;
                    var field = game.GetField(GlobalVars.Layer_Svartalfheim3, 1, 2);
                    field.FillBackground(PlaceID.pid_Floor);
                    field.FillForeground(PlaceID.pid_Undefined);
                    field.Creatures.Clear();
                    field.Items.Clear();
                    hero.TransferTo(GlobalVars.Layer_Svartalfheim3, 1, 2, 10, 10, StaticData.MapArea, true, false);
                    var wand = Supply(hero, "Wand_Wishing");
                    wand.Bonus = 2;
                    Wish(hero, wand, "paper funnel", spendTurn: true);
                    Assert.AreEqual(1, Count(hero, sign));
                    var paper = hero.FindItem(sign);
                    Assert.IsFalse(paper.Flags.Contains(ItemFlags.if_ThrowWeapon));
                    QuestAcquisitionTests.Act(game, CreatureAction.caItemDrop, paper.UID);
                    Assert.AreSame(paper, field.FindItem(10, 10));
                    Assert.AreEqual(0, Count(hero, sign));
                    Assert.AreEqual(1, field.Creatures.Count);
                    game.SaveGame(Slot);
                    turn = hero.Turn;
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = Start(false)) {
                    var hero = game.Player;
                    var field = hero.CurrentField;
                    var paper = (Item)field.FindItem(10, 10);
                    Assert.AreEqual(sign, paper.Entry.Sign);
                    QuestAcquisitionTests.Act(game, CreatureAction.caItemPickup, paper.UID);
                    QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, paper.UID);
                    QuestAcquisitionTests.Act(game, CreatureAction.caItemRemove, hero.PrimaryWeapon.UID);
                    QuestAcquisitionTests.Act(game, CreatureAction.caItemWear, paper.UID);
                    Assert.IsNull(hero.PrimaryWeapon);
                    Assert.IsFalse(paper.InUse);
                    var host = (TestHost)GlobalVars.nwrHost;
                    host.Messages.Clear();
                    QuestAcquisitionTests.Act(game, CreatureAction.caAttackShoot, Directions.DtEast);
                    CollectionAssert.Contains(host.Messages, BaseLocale.GetStr(RS.rs_WeaponNotChoosed));
                    Assert.AreEqual(turn + 5, hero.Turn);
                    Assert.AreSame(hero, paper.Owner);
                    Assert.AreEqual(1, field.Creatures.Count);
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = Start(false)) {
                    var hero = game.Player;
                    Assert.AreEqual(1, Count(hero, sign));
                    Assert.AreEqual(1, hero.FindItem("Wand_Wishing").Bonus);
                    Assert.AreEqual(0, hero.CurrentField.Items.Count);
                    Assert.AreEqual(1, hero.CurrentField.Creatures.Count);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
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

        // Printed pp. 37, 42, 50. Characterize the remake's current awards.
        [Test]
        public void WishedBagsAndAlchemyPotions_AllowDuplicatesAfterPackingAndReload()
        {
            using (new SeededEngine(37)) {
                using (var game = Start()) {
                    var hero = game.Player;
                    var wand = Supply(hero, "Wand_Wishing");
                    wand.Bonus = 7;

                    WishForOne(hero, wand, "RedBag", 0);
                    var outerBag = hero.FindItem("RedBag");
                    WishForOne(hero, wand, "RedBag", 1);
                    Item innerBag = null;
                    for (int i = 0; i < hero.Items.Count; ++i) {
                        var item = hero.Items[i];
                        if (item.Entry.Sign == "RedBag" && item != outerBag) innerBag = item;
                    }
                    Assert.IsNotNull(innerBag);

                    WishForOne(hero, wand, "Potion_Music", 0);
                    WishForOne(hero, wand, "Potion_SecondLife", 0);
                    Assert.IsTrue(hero.PutInBag(outerBag, innerBag));
                    Assert.IsTrue(hero.PutInBag(outerBag, hero.FindItem("Potion_Music")));
                    Assert.IsTrue(hero.PutInBag(outerBag, hero.FindItem("Potion_SecondLife")));
                    Assert.AreEqual(3, wand.Bonus);
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = Start(false)) {
                    var hero = game.Player;
                    var wand = hero.FindItem("Wand_Wishing");
                    var bag = hero.FindItem("RedBag");
                    Assert.AreEqual(3, wand.Bonus);
                    Assert.AreEqual(3, bag.Contents.Count);
                    string[] packedSigns = { "RedBag", "Potion_Music", "Potion_SecondLife" };
                    for (int i = 0; i < packedSigns.Length; ++i) {
                        var packed = (Item)bag.Contents[i];
                        Assert.AreEqual(packedSigns[i], packed.Entry.Sign);
                        Assert.AreSame(bag, packed.Owner);
                    }

                    WishForOne(hero, wand, "RedBag", 1);
                    WishForOne(hero, wand, "Potion_Music", 0);
                    WishForOne(hero, wand, "Potion_SecondLife", 0);
                    Assert.AreEqual(3, bag.Contents.Count);
                    Assert.AreEqual(0, wand.Bonus);
                    Assert.AreEqual(7, hero.Turn);
                }
            }
        }

        private static void WishForOne(Player hero, Item wand, string sign, int initialCount)
        {
            Assert.AreEqual(initialCount, Count(hero, sign), sign);
            int items = hero.Items.Count;
            Wish(hero, wand, hero.Space.FindDataEntry(sign).Name, spendTurn: true);
            Assert.AreEqual(initialCount + 1, Count(hero, sign), sign);
            Assert.AreEqual(items + 1, hero.Items.Count, sign);
        }

        [Test]
        public void ExactWishName_WinsOverEarlierPartialMatch()
        {
            using var seed = new SeededEngine(38);
            using var game = Start();
            var hero = game.Player;
            var wand = Supply(hero, "Wand_Wishing");
            wand.Bonus = 6;
            foreach (string sign in new[] { "Anvil", "PlatinumAnvil", "Gem_Diamond", "DiamondNeedle", "Shield_1", "Sword_1" })
                WishForOne(hero, wand, sign, 0);
            Assert.AreEqual(0, wand.Bonus);
            Assert.AreEqual(6, hero.Turn);
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            Assert.AreEqual(1, Count(game.Player, "Anvil"));
            Assert.AreEqual(1, Count(game.Player, "PlatinumAnvil"));
        }

        // WISH-03, printed pp. 37–38, 49–50. Keep the requests fixed and
        // put Luck on either side of the guide's quantity and bonus limit.
        [Test]
        public void WishModifiers_CompareEnglishNamesAndQuantitiesAcrossLuckBoundary()
        {
            foreach (int luck in new[] { 11, 13 }) {
                using (new SeededEngine(38)) {
                    int fireCharges, ringBonus;
                    ItemState potionState;
                    using (var game = Start()) {
                        var hero = game.Player;
                        hero.Luck = luck;
                        var wand = Supply(hero, "Wand_Wishing");
                        wand.Bonus = 9;
                        var messages = ((TestHost)GlobalVars.nwrHost).Messages;
                        foreach (string request in new[] {
                            "12 green lumps", "+12 ring of agility", "blessed potion of experience",
                            "cursed potion of experience", "wand of fire (12)"
                        }) {
                            messages.Clear();
                            int before = hero.Items.Count;
                            Wish(hero, wand, request, spendTurn: true);
                            CollectionAssert.Contains(messages, BaseLocale.GetStr(RS.rs_NoSuchItem), request);
                            Assert.AreEqual(before, hero.Items.Count, request);
                        }

                        Assert.AreEqual(0, Count(hero, "GreenLump"));
                        Wish(hero, wand, "12 green lump", spendTurn: true);
                        Assert.AreEqual(12, Count(hero, "GreenLump"));
                        WishForOne(hero, wand, "Ring_Agility", 0);
                        WishForOne(hero, wand, "Potion_Experience", 0);
                        WishForOne(hero, wand, "Wand_Fire", 0);
                        var fire = hero.FindItem("Wand_Fire");
                        fireCharges = fire.Bonus;
                        Assert.That(fireCharges, Is.InRange(fire.Entry.BonusRange.Min, fire.Entry.BonusRange.Max));
                        ringBonus = hero.FindItem("Ring_Agility").Bonus;
                        potionState = hero.FindItem("Potion_Experience").State;
                        Assert.AreEqual(luck, hero.Luck);
                        game.SaveGame(Slot);
                        LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                    }
                    using (var game = Start(false)) {
                        var hero = game.Player;
                        Assert.AreEqual(luck, hero.Luck);
                        Assert.AreEqual(9, hero.Turn);
                        Assert.AreEqual(0, hero.FindItem("Wand_Wishing").Bonus);
                        Assert.AreEqual(12, Count(hero, "GreenLump"));
                        Assert.AreEqual(fireCharges, hero.FindItem("Wand_Fire").Bonus);
                        Assert.AreEqual(ringBonus, hero.FindItem("Ring_Agility").Bonus);
                        Assert.AreEqual(potionState, hero.FindItem("Potion_Experience").State);
                        Console.WriteLine("Luck {0}, 12 green lump, Agility {1}, Experience {2}, Fire {3} charges",
                            luck, ringBonus, potionState, fireCharges);
                        LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                    }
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
                var messages = ((TestHost)GlobalVars.nwrHost).Messages;
                foreach (string invalid in new[] {
                    "3 green unknown", "0 green lump", "65536 green lump", "3", " ",
                    "2 ring of invisibility"
                }) {
                    messages.Clear();
                    Wish(hero, wand, invalid);
                    CollectionAssert.Contains(messages, BaseLocale.GetStr(RS.rs_NoSuchItem), invalid);
                    Assert.AreEqual(items, hero.Items.Count, invalid);
                }
                Assert.AreEqual(before + 3, Count(hero, "GreenLump"));
            }
        }
    }
}
