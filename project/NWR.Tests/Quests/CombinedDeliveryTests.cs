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

        private static int[] Recipients() => new[] {
            GlobalVars.cid_Hela, GlobalVars.cid_Thor, GlobalVars.cid_Tyr,
            GlobalVars.cid_Freyr, GlobalVars.cid_Odin, GlobalVars.cid_Heimdall
        };

        internal static void CheckAllDelivered(NWGameSpace game)
        {
            CheckProgress(game, Recipients(), Items.Length, packed: false);
        }

        private static void CheckProgress(NWGameSpace game, int[] recipients, int delivered, bool packed)
        {
            Assert.AreEqual(CreatureState.Alive, game.Player.State);
            Assert.AreEqual(Items.Length, game.QuestsCount);
            Assert.AreEqual(delivered == Items.Length, game.IsRagnarok, "only Gjall starts the battle");
            Item bag = packed ? game.Player.FindItem("RedBag") : null;
            if (packed) {
                Assert.IsNotNull(bag);
                Assert.AreSame(game.Player, bag.Owner);
                Assert.AreEqual(Items.Length - delivered, bag.Contents.Count);
            }
            for (int i = 0; i < Items.Length; i++) {
                int id = game.FindDataEntry(Items[i]).GUID;
                bool complete = i < delivered;
                bool inside = packed && !complete;
                var expected = complete ? QuestItemState.Completed
                    : inside ? QuestItemState.None : QuestItemState.Founded;
                Assert.AreEqual(expected, game.CheckQuestItem(id, recipients[i]), Items[i]);
                NWCreature god = game.FindCreature(recipients[i]);
                Assert.IsNotNull(god, Items[i]);
                Assert.AreEqual(complete ? 1 : 0, QuestAcquisitionTests.CountItems(god, Items[i]), Items[i]);
                Assert.AreEqual(!complete && !inside ? 1 : 0,
                    QuestAcquisitionTests.CountItems(game.Player, Items[i]), Items[i]);
                var owner = complete ? god : game.Player;
                var item = inside ? (Item)bag.Contents.FindByCLSID(id) : (Item)owner.Items.FindByCLSID(id);
                Assert.IsNotNull(item, Items[i]);
                Assert.AreEqual(1, item.Count, Items[i]);
                Assert.AreSame(inside ? (object)bag : owner, item.Owner, Items[i]);
                if (id == GlobalVars.iid_SoulTrapping_Ring) {
                    Assert.AreEqual(GlobalVars.cid_Thokk, item.Bonus);
                    Assert.AreEqual(complete, game.FindCreature(GlobalVars.cid_Balder) != null);
                }
                MainQuest quest = QuestValidationTests.RequireQuest(game, id);
                // Opening an unfinished journal entry refreshes it from loose inventory.
                if (inside) Assert.IsNotEmpty(quest.Description);
                Assert.AreEqual(recipients[i], quest.DeityID, Items[i]);
                Assert.AreEqual(expected, quest.Stage, Items[i]);
                Assert.AreEqual(complete, quest.IsComplete, Items[i]);
            }
        }

        [Test]
        public void SixDeliveries_GjallLast_ReloadAndWinTheBattle()
        {
            DeliverAll(packed: false);
        }

        [Test]
        public void SixPackedGifts_WaitReloadAndUnpackOneAtEachRecipient()
        {
            DeliverAll(packed: true);
        }

        private static void Visit(Player hero, NWCreature god)
        {
            var field = god.CurrentField;
            var pos = field.GetNearestPlace(god.PosX, god.PosY, 1, true, hero.Movements);
            Assert.IsFalse(pos.IsEmpty, god.Name);
            hero.TransferTo(god.LayerID, field.Coords.X, field.Coords.Y, pos.X, pos.Y,
                StaticData.MapArea, true, false);
            Assert.AreSame(field, hero.CurrentField);
            Assert.IsTrue(hero.IsNear(god.Location));
        }

        private static void DeliverAll(bool packed)
        {
            using (new SeededEngine(59)) {
                string root = AppDomain.CurrentDomain.BaseDirectory;
                const int slot = SaveLoadScenarios.TestSlot;
                NWGameSpace game = HarnessBootstrap.Init(root);
                SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
                game.LoadGame(slot);
                var recipients = Recipients();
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
                CheckProgress(game, recipients, 0, false);
                if (packed) {
                    var bag = TestWorld.SpawnItem(hero, "RedBag", 1, true);
                    foreach (var sign in Items) Assert.IsTrue(hero.PutInBag(bag, hero.FindItem(sign)), sign);
                    CheckProgress(game, recipients, 0, true);
                }

                // Stage travel to the existing recipients. Protect the hero in
                // Niflheim, against Hela's attacks and on the burning bridge.
                hero.SetAbility(AbilityID.Resist_Cold, 100);
                hero.SetAbility(AbilityID.Resist_Heat, 100);
                hero.AddEffect(EffectID.eid_Invulnerable, ItemState.is_Normal, EffectAction.ea_Persistent, 20, "");
                for (int i = 0; i < recipients.Length; i++) {
                    int id = game.FindDataEntry(Items[i]).GUID;
                    int deity = recipients[i];
                    Visit(hero, game.FindCreature(deity));
                    if (packed) {
                        TestWorld.RunTurns(game, 1);
                        CheckProgress(game, recipients, i, true);
                        game.SaveGame(slot);
                        game.LoadGame(slot);
                        LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                        CheckProgress(game, recipients, i, true);
                        hero = game.Player;
                        // The recipient may have walked away during the packed turn.
                        Visit(hero, game.FindCreature(deity));
                        var bag = hero.FindItem("RedBag");
                        var gift = (Item)bag.Contents.FindByCLSID(id);
                        Assert.IsTrue(hero.TakeFromBag(bag, gift));
                        Assert.AreSame(gift, hero.Items.FindByCLSID(id));
                        Assert.AreEqual(QuestItemState.Founded, game.CheckQuestItem(id, deity));
                    }
                    var loose = hero.Items.FindByCLSID(id);
                    Assert.AreEqual(packed ? 2 * i + 1 : i, hero.Turn);
                    TestWorld.RunTurns(game, 1);
                    Assert.AreSame(loose, game.FindCreature(deity).Items.FindByCLSID(id));
                    CheckProgress(game, recipients, i + 1, packed);
                    Console.WriteLine("{0} delivered on turn {1}, red bag {2}", Items[i], hero.Turn, packed);
                }

                game.SaveGame(slot);
                game.Dispose();
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                game = HarnessBootstrap.Init(root);
                game.LoadGame(slot);
                LogAssert.RequireLogMarkers(HarnessBootstrap.LogPath, "playerLoad(): ok",
                    "terrainsLoad(): ok", "journalLoad(): ok");
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                CheckProgress(game, recipients, Items.Length, packed);

                WaitForVictory(game, packed ? "Six unpacked deliveries" : "Six deliveries");
                game.Dispose();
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
