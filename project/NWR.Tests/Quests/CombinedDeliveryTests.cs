using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Quests;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

namespace NWR.Tests.Quests
{
    [TestFixture]
    public class CombinedDeliveryTests
    {
        private static readonly string[] Items = {
            "Ring_SoulTrapping", "Mjollnir", "DwarvenArm", "Mimming", "Gungnir", "Gjall"
        };

        private static void CheckProgress(NWGameSpace game, int[] recipients, int delivered)
        {
            Assert.AreEqual(CreatureState.Alive, game.Player.State);
            Assert.AreEqual(Items.Length, game.QuestsCount);
            Assert.AreEqual(delivered == Items.Length, game.IsRagnarok, "only Gjall starts the battle");
            for (int i = 0; i < Items.Length; i++) {
                int id = game.FindDataEntry(Items[i]).GUID;
                bool complete = i < delivered;
                var expected = complete ? QuestItemState.Completed : QuestItemState.Founded;
                Assert.AreEqual(expected, game.CheckQuestItem(id, recipients[i]), Items[i]);
                NWCreature god = game.FindCreature(recipients[i]);
                Assert.IsNotNull(god, Items[i]);
                NWCreature owner = complete ? god : game.Player;
                Item item = (Item)owner.Items.FindByCLSID(id);
                Assert.IsNotNull(item, Items[i]);
                Assert.AreSame(owner, item.Owner, Items[i]);
                Assert.IsNull((complete ? game.Player : god).Items.FindByCLSID(id), Items[i] + " duplicated");
                if (id == GlobalVars.iid_SoulTrapping_Ring) {
                    Assert.AreEqual(GlobalVars.cid_Thokk, item.Bonus);
                }
                MainQuest quest = null;
                for (int j = 0; j < game.QuestsCount; j++) {
                    var candidate = (MainQuest)game.GetQuest(j);
                    if (candidate.ArtefactID == id) quest = candidate;
                }
                Assert.IsNotNull(quest, Items[i]);
                Assert.AreEqual(recipients[i], quest.DeityID, Items[i]);
                Assert.AreEqual(expected, quest.Stage, Items[i]);
                Assert.AreEqual(complete, quest.IsComplete, Items[i]);
            }
        }

        [Test]
        public void SixDeliveries_GjallLast_ReloadAndWinTheBattle()
        {
            using (new SeededEngine(59)) {
                string root = AppDomain.CurrentDomain.BaseDirectory;
                const int slot = SaveLoadScenarios.TestSlot;
                NWGameSpace game = HarnessBootstrap.Init(root);
                SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
                game.LoadGame(slot);
                int[] recipients = { GlobalVars.cid_Hela, GlobalVars.cid_Thor, GlobalVars.cid_Tyr,
                    GlobalVars.cid_Freyr, GlobalVars.cid_Odin, GlobalVars.cid_Heimdall };
                Player hero = game.Player;
                foreach (string sign in Items) {
                    int id = game.FindDataEntry(sign).GUID;
                    Item item = (Item)hero.Items.FindByCLSID(id);
                    if (item == null) {
                        item = game.AddItemEx(hero.LayerID, hero.Field.X, hero.Field.Y, hero.PosX, hero.PosY, id);
                        hero.PickupItem(item);
                    }
                    if (id == GlobalVars.iid_SoulTrapping_Ring) item.Bonus = GlobalVars.cid_Thokk;
                }
                CheckProgress(game, recipients, 0);

                // Stage travel to the existing recipients. Protect the hero in
                // Niflheim, against Hela's attacks and on the burning bridge.
                hero.SetAbility(AbilityID.Resist_Cold, 100);
                hero.SetAbility(AbilityID.Resist_Heat, 100);
                hero.AddEffect(EffectID.eid_Invulnerable, ItemState.is_Normal, EffectAction.ea_Persistent, 20, "");
                for (int i = 0; i < recipients.Length; i++) {
                    NWCreature god = game.FindCreature(recipients[i]);
                    var field = god.CurrentField;
                    var pos = field.GetNearestPlace(god.PosX, god.PosY, 1, true, hero.Movements);
                    Assert.IsFalse(pos.IsEmpty, Items[i]);
                    hero.TransferTo(god.LayerID, field.Coords.X, field.Coords.Y, pos.X, pos.Y,
                        StaticData.MapArea, true, false);
                    TestWorld.RunTurns(game, 1);
                    CheckProgress(game, recipients, i + 1);
                }

                game.SaveGame(slot);
                game.Dispose();
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                game = HarnessBootstrap.Init(root);
                game.LoadGame(slot);
                LogAssert.RequireLogMarkers(HarnessBootstrap.LogPath, "playerLoad(): ok",
                    "terrainsLoad(): ok", "journalLoad(): ok");
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                CheckProgress(game, recipients, Items.Length);

                WaitForVictory(game, "Six deliveries");
            }
        }

        internal static void WaitForVictory(NWGameSpace game, string route)
        {
            // Let the active battle run offscreen without staging any casualties.
            var host = (TestHost)GlobalVars.nwrHost;
            int start = game.Player.Turn;
            for (int i = 0; i < 100 && host.RagnarokOutcomes.Count == 0; i++) {
                TestWorld.RunTurns(game, 1);
                Assert.AreEqual(CreatureState.Alive, game.Player.State, "wait " + i);
                Assert.Greater(game.Player.HPCur, 0);
            }
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            Assert.AreEqual(1, host.RagnarokOutcomes.Count, route + " stalled");
            Assert.AreEqual(EventID.event_Victory, host.RagnarokOutcomes[0], route);
            foreach (int id in new[] { GlobalVars.cid_Jormungand, GlobalVars.cid_Garm,
                    GlobalVars.cid_Loki, GlobalVars.cid_Surtr, GlobalVars.cid_Fenrir }) {
                Assert.AreEqual(VolatileState.Destroyed, game.GetVolatileState(id), game.GetDataEntry(id).Sign);
            }
            Console.WriteLine("{0}, then {1} after {2} turns, HP {3}", route,
                host.RagnarokOutcomes[0], game.Player.Turn - start, game.Player.HPCur);
        }
    }
}
