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
using NWR.Tests.Quests;
using ZRLib.Core;
using ZRLib.Grammar;

namespace NWR.Tests.Effects
{
    [TestFixture]
    public class RechargingTests
    {
        [Test]
        public void RandomStartingWands_KeepTheirRolledCharges()
        {
            using (var game = HarnessBootstrap.Init(AppDomain.CurrentDomain.BaseDirectory)) {
                foreach (string sign in new[] { "Sage", "Conjurer" }) {
                    var hero = game.Player;
                    var entry = (CreatureEntry)game.FindDataEntry(sign);
                    int next;
                    using (new SeededEngine(97)) {
                        hero.InitEx(entry.GUID, true, false);
                        next = RandomHelper.GetRandom(1000000);
                    }
                    int count = 0;
                    for (int i = 0; i < hero.Items.Count; i++) {
                        Item item = hero.Items[i];
                        if (item.Kind != ItemKind.ik_Wand) continue;
                        count++;
                        var range = item.Entry.BonusRange;
                        Assert.Greater(range.Min, 0, item.Entry.Sign);
                        Assert.That(item.Bonus, Is.InRange(range.Min, range.Max), sign + " " + item.Entry.Sign);
                    }
                    Assert.That(count, sign == "Sage" ? Is.InRange(3, 5) : Is.InRange(2, 3), sign);

                    // Same kit, with an explicit zero. Retaining the original roll
                    // must consume exactly the same draws as overriding it.
                    var row = Array.Find(entry.Inventory, r => r.ItemSign == "Meta_Rnd_Wand");
                    Assert.IsFalse(row.HasExplicitBonus);
                    try {
                        row.HasExplicitBonus = true;
                        using (new SeededEngine(97)) {
                            hero.InitEx(entry.GUID, true, false);
                            Assert.AreEqual(next, RandomHelper.GetRandom(1000000), sign);
                        }
                        CheckEmptyWands(hero, count);
                    } finally {
                        row.HasExplicitBonus = false;
                    }

                    using (new SeededEngine(97))
                    using (var npc = new NWCreature(game, null)) {
                        npc.InitEx(entry.GUID, true, false);
                        CheckEmptyWands(npc, count);
                    }
                }
            }
        }

        private static void CheckEmptyWands(NWCreature actor, int expected)
        {
            int count = 0;
            for (int i = 0; i < actor.Items.Count; i++) {
                var item = actor.Items[i];
                if (item.Kind != ItemKind.ik_Wand) continue;
                Assert.AreEqual(0, item.Bonus, item.Entry.Sign);
                count++;
            }
            Assert.AreEqual(expected, count);
        }

        private static Item Supply(Player hero, string sign, int bonus = 0)
        {
            var item = TestWorld.SpawnItem(hero, sign, 1, true);
            Assert.IsNotNull(item, sign);
            item.State = ItemState.is_Normal;
            item.Bonus = bonus;
            return item;
        }

        private static void Drink(NWGameSpace game, Item potion)
        {
            var hero = game.Player;
            int turn = hero.Turn;
            game.DoPlayerAction(CreatureAction.caItemUse, potion.UID);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn);
            Assert.AreEqual(-1, hero.Items.IndexOf(potion));
        }

        private static void CheckCharges(Player hero, int fire, int wishing, int tools)
        {
            Assert.AreEqual(fire, hero.FindItem("Wand_Fire").Bonus);
            Assert.AreEqual(wishing, hero.FindItem("Wand_Wishing").Bonus);
            Assert.AreEqual(tools, hero.FindItem("BarbedWhip").Bonus);
            Assert.AreEqual(tools, hero.FindItem("WoodenFlute").Bonus);
            Assert.AreEqual(2, hero.FindItem("FlintKnife").Bonus);
            var bag = hero.FindItem("RedBag");
            Assert.AreEqual(1, bag.Contents.Count);
            var packed = (Item)bag.Contents[0];
            Assert.AreSame(bag, packed.Owner);
            Assert.AreEqual("Wand_Ice", packed.Entry.Sign);
            Assert.AreEqual(7, packed.Bonus);
        }

        // Use the rolled timer from real mead. Only another dose should
        // extend it. A scroll read on the last tick still sees Confusion.
        [Test]
        public void Mead_OneWaitAtExpirySparesTheWandsWithoutCuring()
        {
            const int slot = SaveLoadScenarios.TestSlot;
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", slot);
            using (new SeededEngine(58)) {
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    Supply(hero, "Wand_Wishing", 2);
                    Supply(hero, "Wand_Fire", 7);
                    Supply(hero, "Scroll_Recharging");
                    Assert.IsFalse(hero.Confused);
                    Drink(game, Supply(hero, "Potion_Mead"));
                    var effect = hero.Effects.FindEffectByID(EffectID.eid_Confusion);
                    Assert.IsNotNull(effect);
                    int ticks = effect.Duration;
                    Assert.Greater(ticks, 1);
                    for (int i = ticks; i > 1; --i) {
                        Assert.AreEqual(i, effect.Duration);
                        QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
                    }
                    Assert.AreEqual(1, effect.Duration);
                    game.SaveGame(slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }

                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    var effect = hero.Effects.FindEffectByID(EffectID.eid_Confusion);
                    Assert.AreEqual(1, effect.Duration);
                    Drink(game, Supply(hero, "Potion_Mead"));
                    Assert.AreSame(effect, hero.Effects.FindEffectByID(EffectID.eid_Confusion));
                    Assert.Greater(effect.Duration, 1);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                foreach (bool wait in new[] { true, false }) {
                    using (var game = TravelTests.Load()) {
                        var hero = game.Player;
                        Assert.AreEqual(1, hero.Effects.FindEffectByID(EffectID.eid_Confusion).Duration);
                        if (wait) QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
                        var target = hero.FindItem("Wand_Wishing");
                        var remaining = hero.Effects.FindEffectByID(EffectID.eid_Confusion);
                        int atRead = remaining == null ? 0 : remaining.Duration;
                        FieldPlay.UseScrollOn(game, hero.FindItem("Scroll_Recharging"), EffectID.eid_Recharging, target);
                        Console.WriteLine("Mead, waited {0}, duration at read {1}, Wishing {2}, Fire {3}, turn {4}",
                            wait, atRead, target.Bonus, hero.FindItem("Wand_Fire").Bonus, hero.Turn);
                        Assert.AreEqual(wait ? 3 : 0, target.Bonus);
                        Assert.AreEqual(wait ? 0 : 1, atRead);
                        Assert.AreEqual(wait ? 7 : 0, hero.FindItem("Wand_Fire").Bonus);
                        Assert.IsFalse(hero.Confused);
                        Assert.IsNull(hero.FindItem("Scroll_Recharging"));
                        Assert.IsNotNull(hero.FindItem("Potion_Curing"));
                        LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                    }
                }
            }
        }

        // Characterize C# charge changes with a supplied kit. The village
        // Viking drinks the starting cure either before the read or after reload.
        private static void ReadAfterMead(bool cureFirst)
        {
            string root = AppDomain.CurrentDomain.BaseDirectory;
            const int slot = SaveLoadScenarios.TestSlot;
            using (new SeededEngine(58)) {
                int fire, wishing = cureFirst ? 3 : 0, tools = cureFirst ? 6 : 0;
                using (var game = HarnessBootstrap.Init(root)) {
                    SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
                    game.LoadGame(slot);
                    var hero = game.Player;
                    var target = Supply(hero, "Wand_Fire", 12);
                    Supply(hero, "Wand_Wishing", 3);
                    Supply(hero, "BarbedWhip", 6);
                    Supply(hero, "WoodenFlute", 6);
                    Supply(hero, "FlintKnife", 2);
                    var bag = Supply(hero, "RedBag");
                    Assert.IsTrue(hero.PutInBag(bag, Supply(hero, "Wand_Ice", 7)));
                    var scroll = Supply(hero, "Scroll_Recharging");

                    Drink(game, Supply(hero, "Potion_Mead"));
                    Assert.IsTrue(hero.Confused);
                    if (cureFirst) Drink(game, hero.FindItem("Potion_Curing"));
                    Assert.AreEqual(!cureFirst, hero.Confused);
                    CheckCharges(hero, 12, 3, 6);
                    FieldPlay.UseScrollOn(game, scroll, EffectID.eid_Recharging, target);
                    Assert.IsNull(hero.FindItem("Scroll_Recharging"));
                    fire = target.Bonus;
                    if (cureFirst) Assert.That(fire - 12, Is.InRange(5, 15));
                    else Assert.AreEqual(0, fire);
                    CheckCharges(hero, fire, wishing, tools);
                    game.SaveGame(slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = HarnessBootstrap.Init(root)) {
                    game.LoadGame(slot);
                    var hero = game.Player;
                    Assert.AreEqual(!cureFirst, hero.Confused);
                    Assert.IsNull(hero.FindItem("Scroll_Recharging"));
                    CheckCharges(hero, fire, wishing, tools);
                    if (!cureFirst) Drink(game, hero.FindItem("Potion_Curing"));
                    Assert.IsFalse(hero.Confused);
                    Assert.IsNull(hero.FindItem("Potion_Curing"));

                    // Recharging also revives an empty wand before it is used.
                    var wand = hero.FindItem("Wand_Wishing");
                    FieldPlay.UseScrollOn(game, Supply(hero, "Scroll_Recharging"), EffectID.eid_Recharging, wand);
                    CheckCharges(hero, fire, wishing + 1, tools);
                    Assert.IsNull(hero.FindItem("Amulet_SertrudEye"));
                    QuestAcquisitionTests.Wish(hero, wand, "amulet of Sertrud Eye", spendTurn: true);
                    Assert.IsNotNull(hero.FindItem("Amulet_SertrudEye"));
                    CheckCharges(hero, fire, wishing, tools);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void CureBeforeReading_AddsChargesOnlyToSelectedWand()
        {
            ReadAfterMead(true);
        }

        [Test]
        public void ConfusedReading_DrainsLooseWandsAndToolsButSpareInBagSurvives()
        {
            ReadAfterMead(false);
        }

        private static void CheckRechargeItem(Player hero, string sign, int bonus)
        {
            var item = hero.FindItem(sign);
            Assert.IsNotNull(item, sign);
            Assert.AreSame(hero, item.Owner, sign);
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, sign), sign);
            Assert.AreEqual(ItemState.is_Normal, item.State, sign);
            Assert.AreEqual(bonus, item.Bonus, sign);
        }

        private static void CheckToolRechargeKit(Player hero, int whip, int flute)
        {
            CheckRechargeItem(hero, "BarbedWhip", whip);
            CheckRechargeItem(hero, "WoodenFlute", flute);
            CheckRechargeItem(hero, "FlintKnife", 2);
            CheckRechargeItem(hero, "Wand_Fire", 12);
            Assert.IsFalse(hero.Confused);
        }

        // WAND-05. Give each scroll state the same fixture and recharge rolls.
        private static void RechargeNonWands(ItemState state)
        {
            const string scrollSign = "Scroll_Recharging";
            const int slot = SaveLoadScenarios.TestSlot;
            string root = AppDomain.CurrentDomain.BaseDirectory;
            int finalTurn;
            using (new SeededEngine(58)) {
                using (var game = HarnessBootstrap.Init(root)) {
                    SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
                    game.LoadGame(slot);
                    var hero = game.Player;
                    var host = (TestHost)GlobalVars.nwrHost;
                    var whip = Supply(hero, "BarbedWhip");
                    var flute = Supply(hero, "WoodenFlute", 30);
                    var knife = Supply(hero, "FlintKnife", 2);
                    Supply(hero, "Wand_Fire", 12);
                    int startTurn = hero.Turn;
                    var scrolls = new Item[5];
                    for (int i = 0; i < scrolls.Length; i++) {
                        scrolls[i] = Supply(hero, scrollSign);
                        scrolls[i].State = state;
                    }
                    Assert.AreEqual(5, QuestAcquisitionTests.CountItems(hero, scrollSign));
                    CheckToolRechargeKit(hero, 0, 30);

                    // Mirror clearing the item request without invoking its effect.
                    FieldPlay.RequireControl(game);
                    game.DoPlayerAction(CreatureAction.caItemUse, scrolls[0].UID);
                    Assert.IsNotNull(host.PendingTarget);
                    Assert.AreSame(scrolls[0], host.PendingTarget.Source);
                    Assert.AreEqual(EffectID.eid_Recharging, host.PendingTarget.EffID);
                    Assert.IsTrue(host.PendingTarget.Ext.IsRequire(EffectParams.ep_Item));
                    Assert.AreEqual(startTurn, hero.Turn);
                    Assert.AreEqual(4, QuestAcquisitionTests.CountItems(hero, scrollSign));
                    Assert.AreEqual(-1, hero.Items.IndexOf(scrolls[0]));
                    host.CancelTarget();
                    Assert.IsNull(host.PendingTarget);
                    game.ProcessGameStep();
                    Assert.AreEqual(startTurn + 1, hero.Turn);
                    FieldPlay.RequireSurvival(hero, startTurn);
                    CheckToolRechargeKit(hero, 0, 30);

                    // A regular knife can be selected but only gets a pulse message.
                    host.Messages.Clear();
                    FieldPlay.UseScrollOn(game, scrolls[1], EffectID.eid_Recharging, knife);
                    CollectionAssert.Contains(host.Messages, BaseLocale.Format(RS.rs_WandPulsates,
                        new object[] { knife.GetDeclinableName(Number.nSingle, Case.cNominative, hero.Blindness) }));
                    Assert.AreEqual(3, QuestAcquisitionTests.CountItems(hero, scrollSign));
                    CheckToolRechargeKit(hero, 0, 30);

                    // For the pinned RNG, seeds 8 and 14 give opposite endpoints of 7–15.
                    using (new SeededEngine(8))
                        FieldPlay.UseScrollOn(game, scrolls[2], EffectID.eid_Recharging, whip);
                    Assert.AreEqual(2, QuestAcquisitionTests.CountItems(hero, scrollSign));
                    CheckToolRechargeKit(hero, 15, 30);

                    using (new SeededEngine(14))
                        FieldPlay.UseScrollOn(game, scrolls[3], EffectID.eid_Recharging, whip);
                    Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, scrollSign));
                    CheckToolRechargeKit(hero, 7, 30);

                    using (new SeededEngine(8))
                        FieldPlay.UseScrollOn(game, scrolls[4], EffectID.eid_Recharging, flute);
                    Assert.IsNull(hero.FindItem(scrollSign));
                    CheckToolRechargeKit(hero, 7, 15);
                    finalTurn = hero.Turn;
                    Assert.AreEqual(startTurn + 5, finalTurn);
                    Console.WriteLine("Recharging {0}: whip 0 to 15 to 7, flute 30 to 15. " +
                        "Five reads consumed five scrolls in five turns, including cancellation and the knife.", state);
                    game.SaveGame(slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = HarnessBootstrap.Init(root)) {
                    game.LoadGame(slot);
                    var hero = game.Player;
                    Assert.AreEqual(finalTurn, hero.Turn);
                    FieldPlay.RequireSurvival(hero, finalTurn);
                    Assert.IsNull(hero.FindItem(scrollSign));
                    Assert.IsNull(((TestHost)GlobalVars.nwrHost).PendingTarget);
                    CheckToolRechargeKit(hero, 7, 15);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void NonWandRecharging_BlessedAndCursedReplaceToolChargesAndSpendScrolls()
        {
            RechargeNonWands(ItemState.is_Blessed);
            RechargeNonWands(ItemState.is_Cursed);
        }

        // BUILD-02. Supply a one-charge wand and a normal scroll in the village.
        private static void TrySpentWand(bool rechargeFirst)
        {
            const int slot = SaveLoadScenarios.TestSlot;
            const string wandSign = "Wand_Wishing";
            const string scrollSign = "Scroll_Recharging";
            const string ringSign = "Ring_Regeneration";
            const string wish = "ring of regeneration";
            string root = AppDomain.CurrentDomain.BaseDirectory;
            using (new SeededEngine(58)) {
                using (var game = HarnessBootstrap.Init(root)) {
                    SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
                    game.LoadGame(slot);
                    var hero = game.Player;
                    Assert.IsNull(hero.FindItem(wandSign));
                    Assert.IsNull(hero.FindItem(ringSign));
                    Supply(hero, scrollSign);
                    var wand = Supply(hero, wandSign, 1);
                    QuestAcquisitionTests.Wish(hero, wand, wish, spendTurn: true);
                    Assert.AreSame(wand, hero.FindItem(wandSign));
                    Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, ringSign));
                    game.SaveGame(slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }

                using (var game = HarnessBootstrap.Init(root)) {
                    game.LoadGame(slot);
                    var hero = game.Player;
                    var host = (TestHost)GlobalVars.nwrHost;
                    var wand = hero.FindItem(wandSign);
                    var scroll = hero.FindItem(scrollSign);
                    Assert.IsNotNull(wand);
                    Assert.IsNotNull(scroll);
                    Assert.AreEqual(0, wand.Bonus);
                    Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, ringSign));
                    Assert.IsNull(host.PendingInput);

                    if (rechargeFirst) {
                        FieldPlay.UseScrollOn(game, scroll, EffectID.eid_Recharging, wand);
                        Assert.AreEqual(1, wand.Bonus);
                        Assert.AreSame(wand, hero.FindItem(wandSign));
                        QuestAcquisitionTests.Wish(hero, wand, wish, spendTurn: true);
                        Assert.AreSame(wand, hero.FindItem(wandSign));
                    } else {
                        FieldPlay.RequireControl(game);
                        int turn = hero.Turn;
                        game.DoPlayerAction(CreatureAction.caItemUse, wand.UID);
                        game.ProcessGameStep();
                        FieldPlay.RequireSurvival(hero, turn);
                        Assert.AreEqual(turn + 1, hero.Turn);
                        CollectionAssert.Contains(host.Messages, BaseLocale.GetStr(RS.rs_NoCharges));
                        Assert.IsNull(hero.FindItem(wandSign));
                        Assert.AreSame(scroll, hero.FindItem(scrollSign));
                    }
                    Assert.IsNull(host.PendingInput);
                    Assert.AreEqual(rechargeFirst ? 2 : 1, QuestAcquisitionTests.CountItems(hero, ringSign));
                    game.SaveGame(slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }

                using (var game = HarnessBootstrap.Init(root)) {
                    game.LoadGame(slot);
                    var hero = game.Player;
                    var wand = hero.FindItem(wandSign);
                    FieldPlay.RequireSurvival(hero, hero.Turn);
                    Assert.AreEqual(rechargeFirst ? 2 : 1, QuestAcquisitionTests.CountItems(hero, ringSign));
                    Assert.AreEqual(rechargeFirst ? 0 : 1, QuestAcquisitionTests.CountItems(hero, scrollSign));
                    Assert.AreEqual(rechargeFirst ? 1 : 0, QuestAcquisitionTests.CountItems(hero, wandSign));
                    if (wand != null) Assert.AreEqual(0, wand.Bonus);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void SpentWishingWand_RechargeRestoresWishButEmptyActivationDestroysWand()
        {
            TrySpentWand(rechargeFirst: true);
            TrySpentWand(rechargeFirst: false);
        }
    }
}
