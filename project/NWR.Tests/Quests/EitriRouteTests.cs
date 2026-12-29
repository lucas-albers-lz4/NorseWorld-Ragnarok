using System;
using NUnit.Framework;
using ZRLib.Core;
using NWR.Creatures;
using NWR.Creatures.Brain;
using NWR.Database;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Quests;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

namespace NWR.Tests.Quests
{
    // Strategy Guide, printed pp. 30, 43 and 58. Buy the village anvil,
    // collect the cave scroll and walk to Eitri. Stage Tyr and the replay controls.
    [TestFixture]
    public class EitriRouteTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

        private static NWGameSpace Start()
        {
            NWGameSpace game = HarnessBootstrap.Init(Root);
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            game.LoadGame(Slot);
            NWCreature eitri = game.FindCreature(GlobalVars.cid_Eitri);
            Assert.IsNotNull(eitri);
            Assert.IsNotNull(eitri.FindItem("DwarvenArm"));
            AssertArmQuest(game, QuestItemState.None);
            return game;
        }

        private static void AssertArmQuest(NWGameSpace game, QuestItemState expected)
        {
            Assert.AreEqual(expected, game.CheckQuestItem(GlobalVars.iid_DwarvenArm, GlobalVars.cid_Tyr));
            for (int i = 0; i < game.QuestsCount; i++) {
                MainQuest quest = game.GetQuest(i) as MainQuest;
                if (quest != null && quest.ArtefactID == GlobalVars.iid_DwarvenArm) {
                    Assert.AreEqual(expected, quest.Stage, "Dwarven Arm quest stage");
                    Assert.AreEqual(expected == QuestItemState.Completed, quest.IsComplete);
                    return;
                }
            }
            Assert.Fail("Missing Dwarven Arm quest");
        }

        private static NWGameSpace Reload(NWGameSpace game)
        {
            game.SaveGame(Slot);
            game.Dispose();
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            game = HarnessBootstrap.Init(Root);
            game.LoadGame(Slot);
            LogAssert.RequireLogMarkers(HarnessBootstrap.LogPath, "playerLoad(): ok",
                "terrainsLoad(): ok", "journalLoad(): ok");
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            return game;
        }

        private static TopicEntry Trade(NWCreature eitri)
        {
            var brain = (EitriBrain)eitri.Brain;
            TopicEntry offer = brain.Dialog.GetConversation(0).GetTopic(0).GetTopic(0);
            Assert.IsFalse(string.IsNullOrEmpty(offer.Condition));
            Assert.IsFalse(string.IsNullOrEmpty(offer.Action));
            return offer;
        }

        private static void VisitArmory(NWGameSpace game, NWCreature eitri)
        {
            Player hero = game.Player;
            // Seed 58. The sixth action triggers the village teleport trap.
            int[] keys = { 0, Directions.DtSouthWest, Directions.DtSouth, Directions.DtSouthEast,
                Directions.DtWest, 0, Directions.DtEast, Directions.DtNorthWest, Directions.DtNorth, Directions.DtNorthEast };
            foreach (char key in "36656911111111171757777574117774159777171") {
                int turn = hero.Turn;
                game.DoPlayerAction(key == '5' ? CreatureAction.caWait : CreatureAction.caMove, keys[key - '0']);
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.AreEqual(CreatureState.Alive, hero.State);
            }
            Item anvil = (Item)hero.CurrentField.Items.FindByCLSID(GlobalVars.iid_Anvil);
            Assert.IsNotNull(anvil);
            Assert.AreEqual(anvil.Location, hero.Location);
            var merchant = (NWCreature)hero.CurrentField.FindBuilding(hero.PosX, hero.PosY).Holder;
            Assert.IsTrue(merchant.IsTrader);
            int coins = hero.Money, till = merchant.Money;
            Assert.AreEqual(0, hero.GetDebt(merchant.Name));
            Assert.IsTrue(hero.CanTake(anvil, true));
            Assert.IsTrue(hero.CanBuy(anvil, merchant));
            int price = anvil.GetTradePrice(hero, merchant);
            Assert.Greater(price, 0);
            hero.Buy(anvil, merchant, true);
            Assert.AreSame(anvil, hero.FindItem("Anvil"));
            Assert.AreEqual(price, hero.GetDebt(merchant.Name));
            Assert.AreEqual(coins, hero.Money);
            hero.PayDebt(merchant);
            Assert.AreEqual(coins - price, hero.Money);
            Assert.AreEqual(till + price, merchant.Money);
            Assert.AreEqual(0, hero.GetDebt(merchant.Name));

            // Skip long-distance travel to the existing Great Caves scroll and
            // to the stairs inside Uorik's stronghold. Leave Eitri in place.
            hero.TransferTo(GlobalVars.Layer_Svartalfheim3, 1, 0, 61, 8, StaticData.MapArea, true, false);
            var cave = hero.CurrentField;
            Item scroll = (Item)cave.Items.FindByCLSID(game.FindDataEntry("Scroll_Enchantment").GUID);
            Assert.IsNotNull(scroll);
            Assert.AreEqual(scroll.Location, hero.Location);
            Assert.IsNull(cave.FindBuilding(hero.PosX, hero.PosY));
            Assert.IsTrue(hero.CanTake(scroll, false));
            game.DoPlayerAction(CreatureAction.caItemPickup, scroll.UID);
            game.ProcessGameStep();
            Assert.AreSame(scroll, hero.FindItem("Scroll_Enchantment"));
            Assert.AreEqual(-1, cave.Items.IndexOf(scroll));
            hero.TransferTo(GlobalVars.Layer_Midgard, 4, 6, 29, 7, StaticData.MapArea, true, false);
            game.DoPlayerAction(CreatureAction.caMove, Directions.DtNadir);
            game.ProcessGameStep();
            Assert.AreSame(eitri.CurrentField, hero.CurrentField);
            Assert.AreEqual(17, hero.PosX);
            Assert.AreEqual(12, hero.PosY);
            FieldPlay.Approach(game, eitri, 100);
            Assert.IsTrue(hero.IsNear(eitri.Location));
            Console.WriteLine("Reached Eitri turn " + hero.Turn + ", HP " + hero.HPCur);
        }

        private static Item EnchantAnvil(Player player, bool spare = false)
        {
            Item anvil = spare ? TestWorld.SpawnItem(player, "Anvil", 1, false) : player.FindItem("Anvil");
            Item scroll = spare ? TestWorld.SpawnItem(player, "Scroll_Enchantment", 1, true) : player.FindItem("Scroll_Enchantment");
            Assert.IsNotNull(anvil);
            Assert.IsNotNull(scroll);
            Assert.AreEqual(GlobalVars.iid_Anvil, anvil.CLSID);
            if (spare) scroll.State = ItemState.is_Normal;
            Assert.AreEqual(ItemState.is_Normal, scroll.State);
            var target = new EffectExt();
            target.SetParam(EffectParams.ep_Item, anvil);
            player.UseItem(scroll, target);
            Assert.AreEqual(-1, player.Items.IndexOf(scroll));
            Assert.AreSame(anvil, player.FindItem("PlatinumAnvil"));
            Assert.IsTrue(anvil.Identified);
            return anvil;
        }

        [Test]
        public void PlainAnvilCannotBuyArm_EvenIfTradeActionIsReplayed()
        {
            NWGameSpace game = Start();
            Player player = game.Player;
            NWCreature eitri = game.FindCreature(GlobalVars.cid_Eitri);
            Assert.AreSame(eitri, TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_Eitri));
            Item arm = eitri.FindItem("DwarvenArm");
            Item anvil = TestWorld.SpawnItem(player, "Anvil", 1, true);
            Assert.IsNotNull(anvil);
            TopicEntry trade = Trade(eitri);
            Assert.IsFalse(DialogScript.Check(eitri, player, trade.Condition));
            Assert.IsFalse(DialogScript.Check(eitri, player, trade.Action));
            Assert.AreSame(anvil, player.FindItem("Anvil"));
            Assert.AreSame(arm, eitri.FindItem("DwarvenArm"));
            Assert.IsNull(player.FindItem("DwarvenArm"));
            AssertArmQuest(game, QuestItemState.None);
        }

        [Test]
        public void EnchantAnvil_ExchangeOnce_ReloadAndDeliverArmToTyr()
        {
            using (new SeededEngine(58)) {
                NWGameSpace game = Start();
                Player player = game.Player;
                NWCreature eitri = game.FindCreature(GlobalVars.cid_Eitri);
                Item arm = eitri.FindItem("DwarvenArm");
                VisitArmory(game, eitri);
                Item anvil = EnchantAnvil(player);
                TopicEntry trade = Trade(eitri);
                Assert.IsTrue(DialogScript.Check(eitri, player, trade.Condition));
                Assert.IsTrue(DialogScript.Check(eitri, player, trade.Action));
                Assert.AreSame(arm, player.FindItem("DwarvenArm"));
                Assert.AreSame(anvil, eitri.FindItem("PlatinumAnvil"));
                Assert.AreSame(player, arm.Owner);
                Assert.AreSame(eitri, anvil.Owner);
                Assert.IsNull(player.FindItem("PlatinumAnvil"));
                Assert.IsNull(eitri.FindItem("DwarvenArm"));
                AssertArmQuest(game, QuestItemState.Founded);

                game = Reload(game);
                AssertArmQuest(game, QuestItemState.Founded);
                player = game.Player;
                eitri = game.FindCreature(GlobalVars.cid_Eitri);
                Assert.IsNotNull(eitri.FindItem("PlatinumAnvil"));
                Assert.IsNull(eitri.FindItem("DwarvenArm"));
                arm = player.FindItem("DwarvenArm");
                Assert.IsNotNull(arm);
                // A second offer after reload must not cost another anvil.
                Item spare = EnchantAnvil(player, true);
                trade = Trade(eitri);
                Assert.IsFalse(DialogScript.Check(eitri, player, trade.Condition));
                Assert.IsFalse(DialogScript.Check(eitri, player, trade.Action));
                Assert.AreSame(spare, player.FindItem("PlatinumAnvil"));

                NWCreature tyr = game.FindCreature(GlobalVars.cid_Tyr);
                Assert.IsNotNull(tyr);
                Assert.AreSame(tyr, TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_Tyr));
                TestWorld.RunTurns(game, 1);
                Assert.AreSame(arm, tyr.FindItem("DwarvenArm"));
                Assert.AreSame(tyr, arm.Owner);
                Assert.IsNull(player.FindItem("DwarvenArm"));
                AssertArmQuest(game, QuestItemState.Completed);

                game = Reload(game);
                Assert.IsNull(game.Player.FindItem("DwarvenArm"));
                Assert.IsNotNull(game.FindCreature(GlobalVars.cid_Tyr).FindItem("DwarvenArm"));
                AssertArmQuest(game, QuestItemState.Completed);
            }
        }
    }
}
