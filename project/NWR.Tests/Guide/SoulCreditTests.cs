using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Creatures.Brain;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    // GOD-17, guide pp. 41, 57. Direct melee resolves kill credit without
    // waiting for AI decisions or advancing the off-screen field.
    [TestFixture]
    public class SoulCreditTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private enum Killer { Player, Ally, RemoteAlly }

        private static void Defeat(NWCreature attacker, NWCreature victim)
        {
            Assert.AreSame(attacker.CurrentField, victim.CurrentField);
            Assert.IsTrue(attacker.IsNear(victim.Location));
            Assert.AreEqual(CreatureState.Alive, victim.State);
            for (int i = 0; i < 40 && victim.State == CreatureState.Alive; i++)
                attacker.AttackTo(AttackKind.Melee, victim, null, null);
            Assert.AreEqual(CreatureState.Dead, victim.State, attacker.Name + " vs " + victim.Name);
            Assert.AreSame(attacker, victim.LastAttacker);
        }

        private static void KillRat(NWGameSpace game, Killer killer)
        {
            var player = game.Player;
            var field = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
            for (int x = 10; x <= 12; x++) {
                Assert.IsNull(field.FindCreature(x, 10));
                field.GetTile(x, 10).Background = PlaceID.pid_Grass;
                field.GetTile(x, 10).Foreground = PlaceID.pid_Undefined;
            }
            if (killer != Killer.RemoteAlly)
                player.TransferTo(GlobalVars.Layer_Midgard, 4, 4, 10, 10, StaticData.MapArea, true, false);
            var rat = field.AddCreature(11, 10, game.FindDataEntry("Rat").GUID);
            var ally = field.AddCreature(12, 10, game.FindDataEntry("Swordsman").GUID);
            ally.IsMercenary = true;
            Assert.IsTrue(ally.Mercenary);
            Assert.Greater(((LeaderBrain)player.Brain).IndexOfMember(ally), 0);
            Assert.AreEqual(killer != Killer.RemoteAlly, player.CurrentField == rat.CurrentField);
            Defeat(killer == Killer.Player ? player : ally, rat);
            Assert.AreEqual(CreatureState.Alive, ally.State);
        }

        private static void CheckOffer(NWGameSpace game, int soul, bool accepted)
        {
            var hela = game.FindCreature(GlobalVars.cid_Hela);
            var owner = accepted ? hela : game.Player;
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(owner, "Ring_SoulTrapping"));
            Assert.IsNull((accepted ? game.Player : hela).FindItem("Ring_SoulTrapping"));
            var ring = owner.FindItem("Ring_SoulTrapping");
            Assert.AreSame(owner, ring.Owner);
            Assert.AreEqual(soul, ring.Bonus);
            Assert.IsFalse(ring.InUse);
            var quest = QuestValidationTests.RequireQuest(game, GlobalVars.iid_SoulTrapping_Ring);
            Assert.AreEqual(accepted ? QuestItemState.Completed : QuestItemState.Founded, quest.Stage);
            Assert.AreEqual(accepted, quest.IsComplete);
            var balder = game.FindCreature(GlobalVars.cid_Balder);
            if (!accepted) Assert.IsNull(balder);
            else {
                Assert.IsNotNull(balder);
                Assert.AreEqual(CreatureState.Alive, balder.State);
                Assert.AreSame(game.GetField(GlobalVars.Layer_Asgard, 1, 0), balder.CurrentField);
            }
        }

        private static NWCreature KillWithoutAttacker(NWGameSpace game, string sign)
        {
            var target = TestWorld.PlaceCreatureNearPlayer(game, game.FindDataEntry(sign).GUID);
            Assert.IsNull(target.LastAttacker);
            int xp = game.Player.Experience;
            target.Death("", null);
            Assert.AreEqual(CreatureState.Dead, target.State);
            Assert.IsNull(target.LastAttacker);
            Assert.AreEqual(xp, game.Player.Experience);
            return target;
        }

        [Test]
        public void Thokk_StaysThroughForcedTurnsAndReloadUntilPlayerChoosesToWait()
        {
            using var seed = new SeededEngine(57);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                var ring = hero.FindItem("Ring_SoulTrapping");
                hero.WearItem(ring);
                KillWithoutAttacker(game, "Thokk");
                Assert.AreEqual(GlobalVars.cid_Thokk, ring.Bonus);
                CollectionAssert.Contains(((TestHost)GlobalVars.nwrHost).Messages, BaseLocale.GetStr(RS.rs_ThokkCaptured));
                hero.AddEffect(EffectID.eid_Sleep, ItemState.is_Normal, EffectAction.ea_Persistent, 2, "");
                game.TurnState = TurnState.Skip;
                game.SaveGame(Slot);
            }
            using (var game = TravelTests.Load()) {
                var ring = game.Player.FindItem("Ring_SoulTrapping");
                Assert.AreEqual(TurnState.Skip, game.TurnState);
                game.ProcessGameStep();
                Assert.IsFalse(game.Player.HasTurn());
                KillWithoutAttacker(game, "Rat");
                Assert.AreEqual(GlobalVars.cid_Thokk, ring.Bonus);
                for (int i = 0; i < 3 && game.TurnState != TurnState.Wait; i++) game.ProcessGameStep();
                FieldPlay.RequireControl(game);
                game.SaveGame(Slot);
            }
            using (var game = TravelTests.Load()) {
                var ring = game.Player.FindItem("Ring_SoulTrapping");
                FieldPlay.RequireControl(game);
                var pick = TestWorld.SpawnItem(game.Player, "PickAxe", 1, true);
                var host = (TestHost)GlobalVars.nwrHost;
                game.DoPlayerAction(CreatureAction.caItemUse, pick.UID);
                Assert.IsNotNull(host.PendingTarget);
                host.CancelTarget();
                FieldPlay.RequireControl(game);
                KillWithoutAttacker(game, "Rat");
                Assert.AreEqual(GlobalVars.cid_Thokk, ring.Bonus);
                QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
                game.SaveGame(Slot);
            }
            // A worn ring containing Thokk alone must not grant fresh protection.
            using (var game = TravelTests.Load()) {
                var ring = game.Player.FindItem("Ring_SoulTrapping");
                Assert.AreEqual(GlobalVars.cid_Thokk, ring.Bonus);
                var rat = KillWithoutAttacker(game, "Rat");
                Assert.AreEqual(rat.CLSID, ring.Bonus);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void SameField_OrdinarySoulsReplaceImmediatelyButRemotePlayerCreditDoesNotCount()
        {
            using var seed = new SeededEngine(57);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            using var game = TravelTests.Load();
            var hero = game.Player;
            var ring = hero.FindItem("Ring_SoulTrapping");
            hero.WearItem(ring);
            var rat = KillWithoutAttacker(game, "Rat");
            Assert.AreEqual(rat.CLSID, ring.Bonus);
            var swordsman = KillWithoutAttacker(game, "Swordsman");
            Assert.AreEqual(swordsman.CLSID, ring.Bonus);
            var remote = game.FindCreature(GlobalVars.cid_Thokk);
            Assert.AreNotSame(hero.CurrentField, remote.CurrentField);
            remote.LastAttacker = hero;
            remote.Death("", null);
            Assert.AreEqual(CreatureState.Dead, remote.State);
            Assert.AreEqual(swordsman.CLSID, ring.Bonus);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void ProtectedThokk_RejectMismatchedPlayerFile()
        {
            using var seed = new SeededEngine(57);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            string path = NWGameSpace.GetSaveFile(NWGameSpace.SAVEFILE_PLAYER, Slot);
            var original = System.IO.File.ReadAllBytes(path);
            using (var game = TravelTests.Load()) {
                game.Player.WearItem(game.Player.FindItem("Ring_SoulTrapping"));
                KillWithoutAttacker(game, "Thokk");
                game.SaveGame(Slot);
            }
            System.IO.File.WriteAllBytes(path, original);
            using var mismatched = HarnessBootstrap.Init(AppDomain.CurrentDomain.BaseDirectory);
            var error = Assert.Throws<System.IO.InvalidDataException>(() => mismatched.LoadGame(Slot));
            StringAssert.Contains("Thokk", error.Message);
        }

        [Test]
        public void WornThokkRing_PlayerOrAllyRatKillAcrossFields_CompareHelasResponse()
        {
            foreach (var killer in new[] { Killer.Player, Killer.Ally, Killer.RemoteAlly }) {
                using (new SeededEngine(57)) {
                    SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
                    bool accepted = killer == Killer.RemoteAlly;
                    int soul;
                    using (var game = TravelTests.Load(Slot)) {
                        var hero = game.Player;
                        var ring = hero.FindItem("Ring_SoulTrapping");
                        Assert.AreEqual(0, ring.Bonus);
                        hero.WearItem(ring);
                        var thokk = game.FindCreature(GlobalVars.cid_Thokk);
                        Assert.AreSame(thokk, TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_Thokk));
                        Defeat(hero, thokk);
                        Assert.AreEqual(GlobalVars.cid_Thokk, ring.Bonus);
                        Assert.IsTrue(ring.InUse);
                        // Deliberately leave the ring on for another turn.
                        QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
                        var messages = ((TestHost)GlobalVars.nwrHost).Messages;
                        messages.Clear();
                        KillRat(game, killer);
                        soul = accepted ? GlobalVars.cid_Thokk : game.FindDataEntry("Rat").GUID;
                        Assert.IsTrue(ring.InUse);
                        Assert.AreEqual(soul, ring.Bonus, killer.ToString());
                        Assert.AreEqual(!accepted, messages.Contains(BaseLocale.GetStr(RS.rs_NewSoul)));
                        hero.RemoveItem(ring);
                        CheckOffer(game, soul, false);
                        game.SaveGame(Slot);
                        LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                    }
                    using (var game = TravelTests.Load(Slot)) {
                        CheckOffer(game, soul, false);
                        var hero = game.Player;
                        var ring = hero.FindItem("Ring_SoulTrapping");
                        hero.AddEffect(EffectID.eid_Invulnerable, ItemState.is_Normal, EffectAction.ea_Persistent, 10, "");
                        var hela = TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_Hela);
                        var messages = ((TestHost)GlobalVars.nwrHost).Messages;
                        messages.Clear();
                        QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
                        Assert.AreEqual(!accepted, messages.Contains(BaseLocale.GetStr(RS.rs_HelaIsNotImpressed)));
                        Assert.AreSame(ring, (accepted ? hela : hero).FindItem("Ring_SoulTrapping"));
                        CheckOffer(game, soul, accepted);
                        game.SaveGame(Slot);
                        LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                    }
                    using (var game = TravelTests.Load(Slot)) {
                        CheckOffer(game, soul, accepted);
                        LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                    }
                }
            }
        }
    }
}
