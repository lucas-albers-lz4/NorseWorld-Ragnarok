using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Quests
{
    [TestFixture]
    public class OrbDeliveryTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private const string Orb = "ImprisoningOrb";

        private static void UseOrb(NWGameSpace game, NWCreature target)
        {
            var hero = game.Player;
            var item = hero.FindItem(Orb);
            Assert.AreSame(hero, item.Owner);
            Assert.AreSame(hero.CurrentField, target.CurrentField);
            Assert.IsTrue(game.IsCreatureVisible(target, hero.CurrentField.GetTile(target.PosX, target.PosY)));
            int turn = hero.Turn;
            var host = (TestHost)GlobalVars.nwrHost;
            host.Messages.Clear();
            game.DoPlayerAction(CreatureAction.caItemUse, item.UID);
            Assert.AreSame(item, host.PendingTarget.Source);
            Assert.AreEqual(EffectID.eid_Imprisoning, host.PendingTarget.EffID);
            host.AnswerCreatureTarget(target);
            Assert.IsNull(host.PendingTarget);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn);
            Assert.AreEqual(CreatureState.Alive, hero.State);
        }

        private static NWCreature CheckDelivery(NWGameSpace game, bool delivered)
        {
            var hela = game.FindCreature(GlobalVars.cid_Hela);
            var prison = game.GetField(GlobalVars.Layer_Vanaheim, 0, 0);
            Assert.AreSame(prison, hela.CurrentField);
            Assert.AreSame(hela, prison.FindCreature(hela.PosX, hela.PosY));
            Assert.AreEqual(CreatureState.Alive, hela.State);
            int id = GlobalVars.iid_SoulTrapping_Ring;
            var owner = delivered ? hela : game.Player;
            var ring = (Item)owner.Items.FindByCLSID(id);
            Assert.IsNotNull(ring);
            Assert.AreSame(owner, ring.Owner);
            Assert.AreEqual(GlobalVars.cid_Thokk, ring.Bonus);
            Assert.AreEqual(1, CountItems(owner, "Ring_SoulTrapping"));
            Assert.IsNull((delivered ? game.Player : hela).Items.FindByCLSID(id));
            var expected = delivered ? QuestItemState.Completed : QuestItemState.Founded;
            Assert.AreEqual(expected, game.CheckQuestItem(id, GlobalVars.cid_Hela));
            var quest = QuestValidationTests.RequireQuest(game, id);
            Assert.AreEqual(expected, quest.Stage);
            Assert.AreEqual(delivered, quest.IsComplete);
            var battlefield = game.GetField(GlobalVars.Layer_Asgard, 1, 0);
            int count = 0;
            for (int i = 0; i < battlefield.Creatures.Count; i++)
                if (battlefield.Creatures[i].CLSID == GlobalVars.cid_Balder) count++;
            Assert.AreEqual(delivered ? 1 : 0, count);
            return hela;
        }

        [Test]
        public void Orb_HelaAcceptsThokkBeforeOrAfterBanishmentAndKeepsRingAcrossRecall()
        {
            foreach (bool deliverFirst in new[] { true, false }) {
                using var seed = new SeededEngine(69);
                SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    TestWorld.SpawnItem(hero, Orb, 1, true).State = ItemState.is_Normal;
                    TestWorld.SpawnItem(hero, "Scroll_Recall", 1, true).State = ItemState.is_Normal;
                    hero.FindItem("Ring_SoulTrapping").Bonus = GlobalVars.cid_Thokk;
                    hero.AddEffect(EffectID.eid_Invulnerable, ItemState.is_Normal, EffectAction.ea_Persistent, 100, "");
                    Act(game, CreatureAction.caWait, 0);
                    var hela = game.FindCreature(GlobalVars.cid_Hela);
                    Assert.IsNotNull(hela);
                    Assert.AreSame(hela, TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_Hela));
                    if (deliverFirst) Act(game, CreatureAction.caWait, 0);
                    var village = hero.CurrentField;
                    UseOrb(game, hela);
                    Assert.AreSame(village, hero.CurrentField);
                    Assert.AreEqual(-1, village.Creatures.IndexOf(hela));
                    Assert.AreSame(hela, CheckDelivery(game, deliverFirst));
                    game.SaveGame(Slot);
                }
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    var hela = CheckDelivery(game, deliverFirst);
                    UseOrb(game, hero);
                    Assert.AreSame(hela.CurrentField, hero.CurrentField);
                    if (!deliverFirst) {
                        FieldPlay.Approach(game, hela, 80, () => hela.FindItem("Ring_SoulTrapping") != null);
                        if (hela.FindItem("Ring_SoulTrapping") == null) Act(game, CreatureAction.caWait, 0);
                    }
                    CheckDelivery(game, true);
                    Console.WriteLine("Hela hand-in before imprisonment={0}, together in Vanaheim on turn {1}", deliverFirst, hero.Turn);
                    game.SaveGame(Slot);
                }
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    Assert.AreSame(hero.CurrentField, CheckDelivery(game, true).CurrentField);
                    Act(game, CreatureAction.caItemUse, hero.FindItem("Scroll_Recall").UID);
                    Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
                    CheckDelivery(game, true);
                    game.SaveGame(Slot);
                }
                using (var game = TravelTests.Load()) {
                    Assert.AreEqual(GlobalVars.Land_Village, game.Player.CurrentField.LandID);
                    CheckDelivery(game, true);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
