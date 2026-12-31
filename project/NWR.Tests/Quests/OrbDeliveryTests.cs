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

        private static void Defeat(NWGameSpace game, NWCreature foe)
        {
            var hero = game.Player;
            for (int hit = 0; hit < 40 && foe.State != CreatureState.Dead; hit++) {
                if (!hero.IsNear(foe.Location)) FieldPlay.Approach(game, foe, 90);
                Assert.AreSame(foe, hero.CurrentField.FindCreature(foe.PosX, foe.PosY));
                Act(game, CreatureAction.caAttackMelee,
                    Directions.GetDirByCoords(hero.PosX, hero.PosY, foe.PosX, foe.PosY));
            }
            Assert.AreEqual(CreatureState.Dead, foe.State);
            Assert.AreSame(hero, foe.LastAttacker);
        }

        [Test]
        public void Thokk_ResistsOrbAndRemainsAvailableForSoulCaptureAfterReload()
        {
            using var seed = new SeededEngine(70);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                var orb = TestWorld.SpawnItem(hero, Orb, 1, true);
                orb.State = ItemState.is_Normal;
                hero.AddEffect(EffectID.eid_Invulnerable, ItemState.is_Normal, EffectAction.ea_Persistent, 100, "");
                Act(game, CreatureAction.caWait, 0);
                var thokk = game.FindCreature(GlobalVars.cid_Thokk);
                Assert.IsNotNull(thokk);
                Assert.AreSame(thokk, TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_Thokk));
                hero.Morality = -10;
                UseOrb(game, thokk);
                CollectionAssert.Contains(((TestHost)GlobalVars.nwrHost).Messages,
                    BaseLocale.GetStr(RS.rs_TooMightyAndDoesntSubjectedToIt));
                Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
                Assert.AreSame(hero.CurrentField, thokk.CurrentField);
                Assert.AreSame(orb, hero.FindItem(Orb));
                Assert.IsNull(game.GetField(GlobalVars.Layer_Vanaheim, 0, 0).Creatures.FindByCLSID(GlobalVars.cid_Thokk));
                game.SaveGame(Slot);
            }
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                var thokk = game.FindCreature(GlobalVars.cid_Thokk);
                Assert.AreSame(hero.CurrentField, thokk.CurrentField);
                var ring = hero.FindItem("Ring_SoulTrapping");
                Assert.AreEqual(0, ring.Bonus);
                Act(game, CreatureAction.caItemWear, ring.UID);
                Defeat(game, thokk);
                Assert.AreEqual(GlobalVars.cid_Thokk, ring.Bonus);
                Act(game, CreatureAction.caItemRemove, ring.UID);
                game.SaveGame(Slot);
            }
            using (var game = TravelTests.Load()) {
                var ring = game.Player.FindItem("Ring_SoulTrapping");
                Assert.AreEqual(GlobalVars.cid_Thokk, ring.Bonus);
                Assert.AreSame(game.Player, ring.Owner);
                Assert.IsFalse(ring.InUse);
                Assert.IsNull(game.FindCreature(GlobalVars.cid_Thokk));
                Assert.AreSame(game.Player, game.Player.FindItem(Orb).Owner);
            }
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        // Record the disputed destination, morality reset and Orb retention.
        // Only their persistence and correct inventory ownership are invariants.
        private static (int layer, ExtPoint field, ExtPoint tile, int morality, int orbs) Snapshot(Player hero)
        {
            int orbs = CountItems(hero, Orb);
            Assert.LessOrEqual(orbs, 1);
            if (orbs != 0) Assert.AreSame(hero, hero.FindItem(Orb).Owner);
            Assert.AreSame(hero, hero.FindItem("Ring_SoulTrapping").Owner);
            var field = hero.CurrentField;
            Assert.AreSame(hero, field.FindCreature(hero.PosX, hero.PosY));
            return (hero.LayerID, field.Coords, hero.Location, hero.Morality, orbs);
        }

        [Test]
        public void Vanaheim_LastPrisonerDefeatedReleasesHeroAfterVoluntaryEntryOrBackfire()
        {
            foreach (bool backfire in new[] { false, true }) {
                using var seed = new SeededEngine(70);
                SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
                (int, ExtPoint, ExtPoint, int, int) saved;
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    // Start outside Midgard to distinguish a homecoming from returning to the origin.
                    var origin = game.GetField(GlobalVars.Layer_Svartalfheim3, 1, 2);
                    TestWorld.ClearCreatures(origin);
                    origin.FillBackground(PlaceID.pid_Floor);
                    origin.FillForeground(PlaceID.pid_Undefined);
                    hero.TransferTo(GlobalVars.Layer_Svartalfheim3, 1, 2, 10, 10, StaticData.MapArea, true, false);
                    Assert.AreSame(origin, hero.CurrentField);
                    TestWorld.SpawnItem(hero, Orb, 1, true).State = ItemState.is_Normal;
                    Act(game, CreatureAction.caWait, 0);
                    var rat = origin.AddCreature(11, 10, game.FindDataEntry("Rat").GUID);
                    var prison = game.GetField(GlobalVars.Layer_Vanaheim, 0, 0);
                    // Slot 8 already has 44 inhabitants. Isolate the final prisoner.
                    TestWorld.ClearCreatures(prison);
                    hero.Morality = (sbyte)(backfire ? -10 : 100);
                    UseOrb(game, rat);
                    Assert.AreSame(prison, rat.CurrentField);
                    Assert.AreSame(backfire ? prison : origin, hero.CurrentField);
                    if (!backfire) UseOrb(game, hero);
                    Assert.AreSame(prison, hero.CurrentField);
                    Assert.AreEqual(2, prison.Creatures.Count);
                    saved = Snapshot(hero);
                    Console.WriteLine("Backfire={0} from {1}, morality {2}, orbs {3}, entry messages {4}", backfire,
                        origin.LandEntry.Sign, hero.Morality, CountItems(hero, Orb),
                        string.Join(" / ", ((TestHost)GlobalVars.nwrHost).Messages));
                    game.SaveGame(Slot);
                }
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    Assert.AreEqual(saved, Snapshot(hero));
                    var prison = game.GetField(GlobalVars.Layer_Vanaheim, 0, 0);
                    Assert.AreSame(prison, hero.CurrentField);
                    Assert.AreEqual(2, prison.Creatures.Count);
                    var rat = (NWCreature)prison.Creatures.FindByCLSID(game.FindDataEntry("Rat").GUID);
                    Assert.IsNotNull(rat);
                    var messages = ((TestHost)GlobalVars.nwrHost).Messages;
                    messages.Clear();
                    Defeat(game, rat);
                    if (hero.CurrentField == prison) Act(game, CreatureAction.caWait, 0);
                    Assert.AreSame(game.GetField(GlobalVars.Layer_Svartalfheim3, 1, 2), hero.CurrentField);
                    Assert.AreEqual(backfire ? -10 : 100, hero.Morality);
                    Assert.AreEqual(backfire ? 0 : 1, CountItems(hero, Orb));
                    Assert.AreEqual(0, prison.Creatures.Count);
                    CollectionAssert.Contains(messages, BaseLocale.GetStr(RS.rs_VanaheimIsEmpty));
                    saved = Snapshot(hero);
                    Console.WriteLine("Return to {0}, turn {1}, morality {2}, orbs {3}", hero.CurrentField.LandEntry.Sign,
                        hero.Turn, hero.Morality, CountItems(hero, Orb));
                    game.SaveGame(Slot);
                }
                using (var game = TravelTests.Load()) {
                    Assert.AreEqual(saved, Snapshot(game.Player));
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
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
