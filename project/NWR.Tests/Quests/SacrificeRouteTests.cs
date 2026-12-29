using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Creatures.Brain;
using NWR.Database;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Universe;
using ZRLib.Core;

namespace NWR.Tests.Quests
{
    [TestFixture]
    public class SacrificeRouteTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

        private static NWGameSpace Reload(NWGameSpace game)
        {
            game.SaveGame(Slot);
            game.Dispose();
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            game = HarnessBootstrap.Init(Root);
            game.LoadGame(Slot);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            return game;
        }

        private static void StageOdinVisit(Player hero, NWCreature npc)
        {
            NWField field = npc.CurrentField;
            var tile = npc.GetNearestPlace(1, true);
            Assert.IsFalse(tile.IsEmpty, npc.Name);
            hero.TransferTo(npc.LayerID, field.Coords.X, field.Coords.Y, tile.X, tile.Y,
                StaticData.MapArea, true, false);
            Assert.AreSame(field, hero.CurrentField);
        }

        private static BSLib.ExtPoint EnterTemple(NWGameSpace game, out BSLib.ExtPoint entrance)
        {
            var hero = game.Player;
            var caves = game.GetField(GlobalVars.Layer_Svartalfheim2, 1, 2);
            var temple = game.GetField(GlobalVars.Layer_Svartalfheim3, 1, 2);
            Assert.AreEqual(GlobalVars.Land_Temple, temple.LandID);
            Gate hole = null;
            for (int i = 0; i < caves.Features.Count; i++) {
                var gate = caves.Features[i] as Gate;
                if (gate != null && gate.CLSID == PlaceID.pid_HoleDown) hole = gate;
            }
            Assert.IsNotNull(hole);
            entrance = hole.Location;
            Assert.IsNull(caves.FindCreature(hole.PosX, hole.PosY));
            hero.TransferTo(caves.Layer.EntryID, 1, 2, hole.PosX, hole.PosY, StaticData.MapArea, true, false);
            int turn = hero.Turn;
            game.DoPlayerAction(CreatureAction.caMove, Directions.DtNadir);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn);
            Assert.AreSame(temple, hero.CurrentField);
            Assert.AreEqual(hole.TargetPos, hero.Location);
            Assert.AreSame(hero, temple.FindCreature(hero.PosX, hero.PosY));
            Console.WriteLine("Temple hole at {0} to {1}", hole.Location, hero.Location);

            Assert.IsNull(hero.FindItem("LazlulRope"));
            game.DoPlayerAction(CreatureAction.caMove, Directions.DtZenith);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 2, hero.Turn);
            Assert.AreSame(temple, hero.CurrentField);
            Assert.AreEqual(hole.TargetPos, hero.Location);
            CollectionAssert.Contains(((TestHost)GlobalVars.nwrHost).Messages, BaseLocale.GetStr(RS.rs_NoRope));
            return hole.TargetPos;
        }

        // Guide p. 57. Move between the original captives, then use the same
        // conversation topics and script calls as the NPC window.
        internal static void Resolve(NWGameSpace game, int id, int phrase, bool last)
        {
            Player hero = game.Player;
            var victim = game.FindCreature(id);
            Assert.IsNotNull(victim);
            FieldPlay.Approach(game, victim, 150, allowOccupied: true);
            Console.WriteLine("Reached {0} at {1} on turn {2}", victim.Entry.Sign, hero.Location, hero.Turn);
            var field = hero.CurrentField;
            Assert.AreEqual(GlobalVars.Layer_Svartalfheim3, hero.LayerID);
            var brain = (VictimBrain)victim.Brain;
            TopicEntry root = brain.GetTopic(hero, 0, null, "");
            var wait = brain.GetTopic(hero, 0, root, BaseLocale.GetStr(RS.rs_DoNothing));
            Assert.IsTrue(DialogScript.Check(victim, hero, wait.Action));
            Assert.AreEqual(CreatureState.Alive, victim.State);
            Assert.IsNull(field.Items.FindByCLSID(GlobalVars.iid_Gungnir));

            int turn = hero.Turn;
            var choice = brain.GetTopic(hero, 0, root, BaseLocale.GetStr(phrase));
            var messages = ((TestHost)GlobalVars.nwrHost).Messages;
            messages.Clear();
            Assert.IsTrue(DialogScript.Check(victim, hero, choice.Action));
            Assert.AreEqual(turn, hero.Turn);
            Assert.AreEqual(CreatureState.Dead, victim.State);
            Assert.AreEqual(VolatileState.Destroyed, game.GetVolatileState(id));
            Assert.IsFalse(DialogScript.Check(victim, hero, choice.Action), "stale choice");
            Assert.IsFalse(DialogScript.Check(victim, hero, root.GetTopic(1).Action), "release after death");
            string award = BaseLocale.GetStr(RS.rs_SacrificeAward);
            Assert.AreNotEqual(award, choice.Answer, "the answer must not promise a spear every time");
            Assert.AreEqual(last ? 1 : 0, messages.FindAll(text => text == award).Count);
            CollectionAssert.Contains(messages, BaseLocale.GetStr(RS.rs_VictimKill).Replace("#self#", victim.Name));
            Assert.IsNull(game.FindCreature(GlobalVars.cid_Vidur));
            int spears = 0;
            for (int i = 0; i < field.Items.Count; i++) {
                if (field.Items[i].CLSID == GlobalVars.iid_Gungnir) spears += field.Items[i].Count;
            }
            Assert.AreEqual(last ? 1 : 0, spears);
        }

        [Test]
        public void TempleScout_RemembersAgnarWhileLookingForKetill()
        {
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            using (new SeededEngine(57))
            using (var game = TravelTests.Load()) {
                BSLib.ExtPoint entrance;
                EnterTemple(game, out entrance);
                QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
                var hero = game.Player;
                var temple = hero.CurrentField;
                // Stage the second captive in view at the entrance. The first
                // is across the Temple, out of sight of this starting tile.
                var agnar = game.FindCreature(GlobalVars.cid_Agnar);
                int x = hero.PosX, y = hero.PosY - 1;
                Assert.IsTrue(hero.CanMove(temple, x, y));
                Assert.IsNull(temple.FindCreature(x, y));
                agnar.TransferTo(hero.LayerID, hero.Field.X, hero.Field.Y, x, y, StaticData.MapArea, true, false);
                Assert.IsTrue(game.IsCreatureVisible(agnar, temple.GetTile(x, y)));

                int remembered = CaveScout.RetrieveSpear(game, climbBack: false);
                Assert.GreaterOrEqual(remembered, 1);
                Assert.IsNotNull(hero.FindItem("Gungnir"));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void ThreeSacrifices_ProduceOneSpear_AcrossReloadAndDelivery()
        {
            using (new SeededEngine(57)) {
                var game = HarnessBootstrap.Init(Root);
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                game.LoadGame(Slot);
                BSLib.ExtPoint entrance;
                var exit = EnterTemple(game, out entrance);
                QuestAcquisitionTests.CollectAt(game.Player, "LazlulRope", exit.X, exit.Y);
                Resolve(game, GlobalVars.cid_Ketill, RS.rs_Ketill_DrownHim, false);
                Resolve(game, GlobalVars.cid_Agnar, RS.rs_Agnar_KickOutStump, false);
                game = Reload(game);
                Assert.AreEqual(VolatileState.Destroyed, game.GetVolatileState(GlobalVars.cid_Ketill));
                Assert.AreEqual(VolatileState.Destroyed, game.GetVolatileState(GlobalVars.cid_Agnar));
                Resolve(game, GlobalVars.cid_Haddingr, RS.rs_Haddingr_TwistSpear, true);
                game = Reload(game);
                int spear = GlobalVars.iid_Gungnir, odin = GlobalVars.cid_Odin;
                Player hero = game.Player;
                var temple = hero.CurrentField;
                var reward = (Item)temple.Items.FindByCLSID(spear);
                Assert.IsNotNull(reward);
                Assert.AreEqual(hero.Location, reward.Location);
                Assert.AreEqual(QuestItemState.None, game.CheckQuestItem(spear, odin));
                game.DoPlayerAction(CreatureAction.caItemPickup, reward.UID);
                game.ProcessGameStep();
                Assert.IsNull(temple.Items.FindByCLSID(spear));
                Assert.AreSame(reward, hero.Items.FindByCLSID(spear));
                Assert.AreEqual(QuestItemState.Founded, game.CheckQuestItem(spear, odin));

                QuestAcquisitionTests.WalkTo(hero, exit.X, exit.Y, 100);
                var hole = temple.FindGate(exit.X, exit.Y);
                Assert.AreEqual(PlaceID.pid_HoleUp, hole.CLSID);
                Assert.IsNotNull(hero.FindItem("LazlulRope"));
                int turn = hero.Turn;
                game.DoPlayerAction(CreatureAction.caMove, Directions.DtZenith);
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.AreSame(game.GetField(GlobalVars.Layer_Svartalfheim2, 1, 2), hero.CurrentField);
                Assert.AreEqual(entrance, hero.Location);
                Assert.AreSame(hero, hero.CurrentField.FindCreature(hero.PosX, hero.PosY));
                Assert.AreSame(hero, reward.Owner);
                Console.WriteLine("Climbed out with Gungnir on turn {0}", hero.Turn);

                var recipient = game.FindCreature(odin);
                StageOdinVisit(hero, recipient);
                TestWorld.RunTurns(game, 1);
                Assert.AreSame(recipient, reward.Owner);
                Assert.AreSame(reward, recipient.Items.FindByCLSID(spear));
                Assert.AreEqual(CreatureState.Alive, hero.State);
                game = Reload(game);
                Assert.AreEqual(QuestItemState.Completed, game.CheckQuestItem(spear, odin));
                Assert.IsNull(game.Player.Items.FindByCLSID(spear));
                Assert.IsNotNull(game.FindCreature(odin).Items.FindByCLSID(spear));
            }
        }
    }
}
