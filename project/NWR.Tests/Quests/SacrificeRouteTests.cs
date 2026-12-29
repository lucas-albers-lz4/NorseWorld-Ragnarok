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

        private static void Approach(Player hero, NWCreature npc)
        {
            NWField field = npc.CurrentField;
            var tile = npc.GetNearestPlace(1, true);
            Assert.IsFalse(tile.IsEmpty, npc.Name);
            hero.TransferTo(npc.LayerID, field.Coords.X, field.Coords.Y, tile.X, tile.Y,
                StaticData.MapArea, true, false);
            Assert.AreSame(field, hero.CurrentField);
        }

        // Guide p. 57. Move between the original captives, then use the same
        // conversation topics and script calls as the NPC window.
        private static void Resolve(NWGameSpace game, int id, int phrase, bool last)
        {
            Player hero = game.Player;
            var victim = game.FindCreature(id);
            Assert.IsNotNull(victim);
            Approach(hero, victim);
            var field = hero.CurrentField;
            Assert.AreEqual(GlobalVars.Layer_Svartalfheim3, hero.LayerID);
            var brain = (VictimBrain)victim.Brain;
            TopicEntry root = brain.GetTopic(hero, 0, null, "");
            var wait = brain.GetTopic(hero, 0, root, BaseLocale.GetStr(RS.rs_DoNothing));
            Assert.IsTrue(DialogScript.Check(victim, hero, wait.Action));
            Assert.AreEqual(CreatureState.Alive, victim.State);
            Assert.IsNull(field.Items.FindByCLSID(GlobalVars.iid_Gungnir));

            var choice = brain.GetTopic(hero, 0, root, BaseLocale.GetStr(phrase));
            var messages = ((TestHost)GlobalVars.nwrHost).Messages;
            messages.Clear();
            Assert.IsTrue(DialogScript.Check(victim, hero, choice.Action));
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
        public void ThreeSacrifices_ProduceOneSpear_AcrossReloadAndDelivery()
        {
            using (new SeededEngine(57)) {
                var game = HarnessBootstrap.Init(Root);
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                game.LoadGame(Slot);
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

                var recipient = game.FindCreature(odin);
                Approach(hero, recipient);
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
