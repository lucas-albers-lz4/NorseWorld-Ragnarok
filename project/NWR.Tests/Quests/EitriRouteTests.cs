using System;
using NUnit.Framework;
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
using NWR.Universe;
using ZRLib.Core;
using ZRLib.Map;

namespace NWR.Tests.Quests
{
    // Strategy Guide, printed pp. 11, 30–31, 43 and 58. Buy the village anvil,
    // collect the cave scroll and walk to Eitri. VillagePurchases uses earned
    // supplies and ordinary movement through delivery to Tyr. Other controls stage travel.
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

        internal static void AssertArmQuest(NWGameSpace game, QuestItemState expected)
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

        private static void BuyAndCollect(NWGameSpace game)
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

            // Skip long-distance travel to the existing Great Caves scroll.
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
        }

        private static void VisitArmory(NWGameSpace game, NWCreature eitri)
        {
            BuyAndCollect(game);
            Player hero = game.Player;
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

        private static void Move(NWGameSpace game, int direction)
        {
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, direction);
        }

        private static Item Supply(Player hero, string sign, ItemState state = ItemState.is_Normal)
        {
            var item = TestWorld.SpawnItem(hero, sign, 1, true);
            Assert.IsNotNull(item, sign);
            item.State = state;
            return item;
        }

        private static NWField EnterNidavellir(NWGameSpace game)
        {
            var hero = game.Player;
            var field = game.GetField(GlobalVars.Layer_Midgard, 4, 6);
            hero.TransferTo(GlobalVars.Layer_Midgard, 4, 5, 23, 17, StaticData.MapArea, true, false);
            Assert.IsFalse(field.Visited);
            Move(game, Directions.DtSouth);
            Assert.AreSame(field, hero.CurrentField);
            Assert.IsTrue(field.Visited);
            Assert.AreEqual(PlaceID.pid_StairsDown, field.GetTile(29, 7).ForeBase);
            Assert.IsFalse(field.GetTile(29, 7).HasState(BaseTile.TS_VISITED));
            return field;
        }

        private static void ReadMap(NWGameSpace game, ItemState state)
        {
            var scroll = Supply(game.Player, "Scroll_Cartography", state);
            QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, scroll.UID);
            Assert.IsNull(game.Player.FindItem("Scroll_Cartography"));
        }

        private static void CheckMap(NWGameSpace game, ItemState state)
        {
            var field = game.GetField(GlobalVars.Layer_Midgard, 4, 6);
            var adjacent = game.GetField(GlobalVars.Layer_Midgard, 4, 5);
            bool mapped = state != ItemState.is_Cursed;
            Assert.IsTrue(adjacent.GetTile(23, 17).HasState(BaseTile.TS_VISITED), "previous field");
            Assert.IsFalse(adjacent.GetTile(60, 8).HasState(BaseTile.TS_VISITED), "distant field tile");
            Assert.AreEqual(mapped, field.GetTile(29, 7).HasState(BaseTile.TS_VISITED), "stairs");
            Assert.AreEqual(mapped, field.GetTile(8, 6).HasState(BaseTile.TS_VISITED), "known trap terrain");
            int traps = 0;
            for (int y = 0; y < field.Height; y++) {
                for (int x = 0; x < field.Width; x++) {
                    var tile = (NWTile)field.GetTile(x, y);
                    if (mapped) Assert.IsTrue(tile.HasState(BaseTile.TS_VISITED), "unmapped tile");
                    if (!field.IsTrap(x, y)) continue;
                    traps++;
                    bool known = x == 8 && y == 6;
                    Assert.AreEqual(known || state == ItemState.is_Blessed, tile.Trap_Discovered);
                }
            }
            Assert.AreEqual(10, traps);
        }

        [Test]
        public void Cartography_StairsAndTrapDiscoveryPersistIndependentlyAcrossFields()
        {
            foreach (var state in new[] { ItemState.is_Normal, ItemState.is_Blessed, ItemState.is_Cursed })
            using (new SeededEngine(58)) {
                var game = Start();
                var field = EnterNidavellir(game);
                // Stage prior knowledge of one of the ten existing traps.
                var known = (NWTile)field.GetTile(8, 6);
                Assert.IsTrue(field.IsTrap(8, 6));
                Assert.IsFalse(((NWTile)field.GetTile(63, 11)).Trap_Discovered);
                known.Trap_Discovered = true;
                known.IncludeState(BaseTile.TS_VISITED);
                Console.WriteLine("Reading " + state);
                ReadMap(game, state);
                Assert.AreEqual(state != ItemState.is_Cursed, field.Visited);
                CheckMap(game, state);
                Move(game, Directions.DtNorth);
                Assert.AreSame(game.GetField(GlobalVars.Layer_Midgard, 4, 5), game.Player.CurrentField);
                CheckMap(game, state);
                game = Reload(game);
                CheckMap(game, state);
                Move(game, Directions.DtSouth);
                Assert.AreSame(game.GetField(GlobalVars.Layer_Midgard, 4, 6), game.Player.CurrentField);
                CheckMap(game, state);
                game.Dispose();
            }
        }

        [Test]
        public void ConfusedCartography_NormalScrollStillMapsTheCurrentField()
        {
            using (new SeededEngine(58))
            using (var game = Start()) {
                var field = EnterNidavellir(game);
                TestWorld.ApplyEffect(game.Player, EffectID.eid_Confusion);
                Assert.IsTrue(game.Player.Confused);
                ReadMap(game, ItemState.is_Normal);
                Assert.IsTrue(game.Player.Confused);
                for (int y = 0; y < field.Height; y++)
                    for (int x = 0; x < field.Width; x++)
                        Assert.IsTrue(field.GetTile(x, y).HasState(BaseTile.TS_VISITED));
                Assert.IsFalse(game.GetField(GlobalVars.Layer_Midgard, 4, 5).GetTile(60, 8).HasState(BaseTile.TS_VISITED));
            }
        }

        internal static void ReadEnchantment(NWGameSpace game)
        {
            var hero = game.Player;
            var host = (TestHost)GlobalVars.nwrHost;
            int turn = hero.Turn;
            game.DoPlayerAction(CreatureAction.caItemUse, hero.FindItem("Scroll_Enchantment").UID);
            Assert.AreEqual(EffectID.eid_Enchantment, host.PendingTarget.EffID);
            host.AnswerItemTarget(hero.FindItem("Anvil"));
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn);
            Assert.IsNull(hero.FindItem("Scroll_Enchantment"));
            Assert.IsNotNull(hero.FindItem("PlatinumAnvil"));
        }

        internal static void WalkToWall(NWGameSpace game)
        {
            var field = game.Player.CurrentField;
            foreach (int dir in new[] { Directions.DtSouth, Directions.DtSouth, Directions.DtSouthEast,
                Directions.DtEast, Directions.DtSouthEast }) Move(game, dir);
            Assert.AreEqual(PlaceID.pid_Stalagmite, field.GetTile(27, 5).ForeBase);
        }

        private static void ReachStairs(NWGameSpace game, bool map)
        {
            BuyAndCollect(game);
            var hero = game.Player;
            ReadEnchantment(game);
            var ring = Supply(hero, "Ring_Invisibility");
            QuestAcquisitionTests.Act(game, CreatureAction.caItemWear, ring.UID);
            var field = EnterNidavellir(game);
            int entry = hero.Turn, hp = hero.HPCur;
            var stairs = field.GetTile(29, 7);
            if (map) ReadMap(game, ItemState.is_Normal);
            Assert.AreEqual(map, stairs.HasState(BaseTile.TS_VISITED));
            Assert.IsFalse(stairs.HasState(BaseTile.TS_SEEN));

            // Follow the same scripted steps in both branches, even with the map.
            WalkToWall(game);
            Assert.IsFalse(hero.CanMove(field, 27, 5));
            Assert.AreEqual(map, stairs.HasState(BaseTile.TS_VISITED));
            var amulet = Supply(hero, "Amulet_Ethereality");
            QuestAcquisitionTests.Act(game, CreatureAction.caItemWear, amulet.UID);
            Assert.IsTrue(hero.CanMove(field, 27, 5));
            Assert.IsTrue(amulet.InUse && ring.InUse);
            Assert.AreEqual(map, stairs.HasState(BaseTile.TS_VISITED));
            Move(game, Directions.DtSouthEast);
            Assert.AreEqual(PlaceID.pid_Stalagmite, field.GetTile(hero.PosX, hero.PosY).ForeBase);
            Assert.IsTrue(stairs.HasState(BaseTile.TS_SEEN));
            Assert.IsTrue(stairs.HasState(BaseTile.TS_VISITED));
            Console.WriteLine("First sight from the wall on turn " + hero.Turn);
            Move(game, Directions.DtSouthEast);
            Move(game, Directions.DtSouthEast);
            Assert.AreSame(stairs, field.GetTile(hero.PosX, hero.PosY));
            var guard = game.FindCreature(GlobalVars.cid_Uorik);
            Assert.AreSame(field, guard.CurrentField);
            Assert.IsTrue(hero.IsNear(guard.Location));
            Assert.AreEqual(hp, hero.HPCur);
            Assert.AreEqual(entry + (map ? 10 : 9), hero.Turn);
            Console.WriteLine("Map {0}, entered {1}, reached stairs {2}", map, entry, hero.Turn);
        }

        [Test]
        public void Armory_RemoveInvisibilityOnTheStairs_UorikAttacks()
        {
            using (new SeededEngine(58))
            using (var game = Start()) {
                ReachStairs(game, false);
                var hero = game.Player;
                var guard = game.FindCreature(GlobalVars.cid_Uorik);
                game.DoPlayerAction(CreatureAction.caItemRemove, hero.FindItem("Ring_Invisibility").UID);
                game.ProcessGameStep();
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Invisibility));
                Assert.AreSame(guard, hero.LastAttacker);
                Assert.AreEqual(CreatureState.Dead, hero.State);
            }
        }

        [Test]
        public void Armory_CartographyOrSight_PassUorikAndReturnWithOneArm()
        {
            foreach (bool map in new[] { false, true })
            using (new SeededEngine(58)) {
                var game = Start();
                ReachStairs(game, map);
                ExchangeAndReturn(game, temporaryPhase: false).Dispose();
            }
        }

        internal static void DrinkPhasing(NWGameSpace game)
        {
            var hero = game.Player;
            int count = QuestAcquisitionTests.CountItems(hero, "Potion_Phasing");
            Assert.Greater(count, 0);
            Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Phase));
            QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, hero.FindItem("Potion_Phasing").UID);
            Assert.AreEqual(count - 1, QuestAcquisitionTests.CountItems(hero, "Potion_Phasing"));
            Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Phase));
        }

        internal static void WaitOutPhasing(NWGameSpace game)
        {
            // Let the effect expire on open ground before starting the
            // next walk so the route cannot rely on crossing more rock.
            int start = game.Player.Turn;
            while (game.Player.Effects.FindEffectByID(EffectID.eid_Phase) != null) {
                Assert.Less(game.Player.Turn - start, 35);
                QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
            }
        }

        private static void BuyArmorySupplies(NWGameSpace game)
        {
            var hero = game.Player;
            VillageShop.Pay(hero, VillageShop.FindSupply(game, "Anvil", 32));

            // Trade away the starting soul-trapping ring, giving up its use
            // for Thokk. The merchant buying it is also the anvil seller.
            var shop = hero.CurrentField.FindBuilding(hero.PosX, hero.PosY);
            var merchant = (NWCreature)shop.Holder;
            var ring = hero.FindItem("Ring_SoulTrapping");
            if (ring.InUse) VillageShop.Equip(game, ring, false);
            Assert.IsTrue(ring.Ware && merchant.CanBuy(ring, hero));
            int price = ring.GetTradePrice(merchant, hero), coins = hero.Money, till = merchant.Money;
            merchant.Buy(ring, hero, true);
            Assert.AreEqual(coins + price, hero.Money);
            Assert.AreEqual(till - price, merchant.Money);
            Assert.IsNull(hero.FindItem("Ring_SoulTrapping"));
            VillageShop.Pay(hero, VillageShop.FindSupply(game, "Potion_Phasing", 65));
            VillageShop.Pay(hero, VillageShop.FindSupply(game, "Ring_Invisibility", 120));
            for (int i = 0; i < 2; i++)
                VillageShop.Pay(hero, VillageShop.FindSupply(game, "Potion_Phasing", 40));
            Assert.AreEqual(3, QuestAcquisitionTests.CountItems(hero, "Potion_Phasing"));
            Assert.AreEqual(1908, hero.Money);
            VillageShop.Equip(game, hero.FindItem("Ring_Invisibility"), true);
        }

        // Known stair positions in the slot 8 world. The driver sees the
        // whole layer, including traps and occupants. Every step costs a turn.
        internal static void DescendToGreatCaves(NWGameSpace game)
        {
            var hero = game.Player;
            void Descend(int fx, int fy, int x, int y, int land, bool askPassage = false)
            {
                var field = game.GetField(hero.LayerID, fx, fy);
                OdinRoute.Walk(hero, field.GetLayerTileCoords(x, y), askPassage: askPassage);
                Assert.AreEqual(PlaceID.pid_StairsDown, field.GetTile(x, y).ForeBase);
                Move(game, Directions.DtNadir);
                Assert.AreEqual(land, hero.CurrentField.LandID);
                Console.WriteLine("Entered {0} turn {1} with {2} HP", hero.CurrentField.LandEntry.Sign,
                    hero.Turn, hero.HPCur);
            }

            Descend(4, 4, 37, 2, GlobalVars.Land_Caves, askPassage: true);
            Descend(2, 0, 17, 15, GlobalVars.Land_DeepCaves);
            Descend(1, 0, 73, 8, GlobalVars.Land_GreatCaves);
            Assert.AreEqual(49, hero.PosX);
            Assert.AreEqual(15, hero.PosY);
        }

        internal static void ClimbBackToForest(NWGameSpace game)
        {
            // The shortest return path in Deep Caves takes the invisible
            // Viking into a lethal fight. Detour around swordsmen and archmages.
            var hero = game.Player;
            var layer = hero.CurrentField.Layer;
            var upper = layer.GetField(2, 0);
            const int width = StaticData.FieldWidth, height = StaticData.FieldHeight;
            bool Passable(int x, int y)
            {
                var field = layer.GetField(x / width, y / height);
                int tx = x % width, ty = y % height;
                var npc = (NWCreature)field.FindCreature(tx, ty);
                if (npc != null && (!hero.IsEnemy(npc) || npc.Entry.Sign == "Swordsman" ||
                    npc.Entry.Sign == "Archmage")) return false;
                return !field.IsTrap(tx, ty) && hero.CanMove(field, tx, ty);
            }

            void Walk(int tx, int ty)
            {
                var goal = upper.GetLayerTileCoords(tx, ty);
                int start = hero.Turn;
                while (true) {
                    var here = hero.CurrentField.GetLayerTileCoords(hero.Location);
                    if (here.Equals(goal)) break;
                    Assert.Less(hero.Turn - start, 250, "Deep Caves ascent from " + here);
                    int dir = FieldPlay.Search(here, layer.Width, layer.Height, FieldPlay.Order,
                        Passable, (x, y) => x == goal.X && y == goal.Y ? 0 : -1, out _);
                    if (dir == Directions.DtNone) QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
                    else Move(game, dir);
                }
            }

            // Detour to a known scroll before leaving the Deep Caves.
            Walk(34, 17);
            Assert.IsNull(hero.FindItem("Scroll_Knowledge"));
            QuestAcquisitionTests.CollectAt(hero, "Scroll_Knowledge", 34, 17);
            Console.WriteLine("Collected Knowledge on turn " + hero.Turn);
            Walk(54, 16);
            Move(game, Directions.DtZenith);
            Assert.AreEqual(GlobalVars.Land_Caves, hero.CurrentField.LandID);
            OdinRoute.Walk(hero, game.GetField(hero.LayerID, 1, 2).GetLayerTileCoords(15, 13));
            Move(game, Directions.DtZenith);
            Assert.AreEqual(GlobalVars.Land_Forest, hero.CurrentField.LandID);
            Console.WriteLine("Resurfaced turn {0} with {1} HP", hero.Turn, hero.HPCur);
        }

        internal static NWField CrossMountainBorder(NWGameSpace game)
        {
            var hero = game.Player;
            var forest = hero.CurrentField;
            OdinRoute.Walk(hero, forest.GetLayerTileCoords(27, 16));
            Assert.AreEqual(PlaceID.pid_Mountain, forest.GetTile(27, 17).ForeBase);
            Assert.AreEqual(0, hero.GetAbility(AbilityID.Ab_Levitation));
            Assert.IsFalse(hero.CanMove(forest, 27, 17));

            // Knowledge teaches a random lesson. Select a Levitation roll
            // here to test the crossing independently of lesson frequency.
            var knowledge = hero.FindItem("Scroll_Knowledge");
            Assert.IsNotNull(knowledge);
            using (new SeededEngine(28))
                QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, knowledge.UID);
            Assert.IsNull(hero.FindItem("Scroll_Knowledge"));
            Assert.AreEqual(1, hero.GetAbility(AbilityID.Ab_Levitation));
            Assert.IsTrue(hero.CanMove(forest, 27, 17));
            Move(game, Directions.DtSouth);
            Assert.AreSame(hero, forest.FindCreature(27, 17));
            Console.WriteLine("Crossed onto the mountain on turn " + hero.Turn);

            var north = game.GetField(GlobalVars.Layer_Midgard, 4, 5);
            OdinRoute.Walk(hero, north.GetLayerTileCoords(23, 17));
            Assert.AreSame(north, hero.CurrentField);
            Move(game, Directions.DtSouth);
            var field = game.GetField(GlobalVars.Layer_Midgard, 4, 6);
            Assert.AreSame(field, hero.CurrentField);
            Assert.AreEqual(GlobalVars.Land_Nidavellir, field.LandID);
            Console.WriteLine("Entered the Armory field on turn " + hero.Turn);
            return field;
        }

        [Test]
        public void VillagePurchases_ReachGreatCavesAndReturnFromEitriWithThreePhasingPotions()
        {
            using (new SeededEngine(11)) {
                var game = Start();
                var hero = game.Player;
                BuyArmorySupplies(game);

                DescendToGreatCaves(game);
                QuestAcquisitionTests.WalkTo(hero, 56, 11);
                using (new SeededEngine(10)) DrinkPhasing(game);
                QuestAcquisitionTests.CollectAt(hero, "Scroll_Enchantment", 61, 8);
                QuestAcquisitionTests.WalkTo(hero, 49, 15);
                Move(game, Directions.DtZenith);
                Assert.AreEqual(GlobalVars.Land_DeepCaves, hero.CurrentField.LandID);
                ReadEnchantment(game);
                Console.WriteLine("Platinum Anvil on turn " + hero.Turn);
                WaitOutPhasing(game);

                ClimbBackToForest(game);
                game = TradeAcrossMountain(game);
                DeliverArm(game);
                int turn = game.Player.Turn, hp = game.Player.HPCur;
                using (var restored = Reload(game)) {
                    CheckDelivery(restored);
                    Assert.AreEqual(turn, restored.Player.Turn);
                    Assert.AreEqual(hp, restored.Player.HPCur);
                    Console.WriteLine("Tyr retained the arm after reload on turn {0}, HP {1}", turn, hp);
                }
            }
        }

        internal static NWGameSpace TradeAcrossMountain(NWGameSpace game)
        {
            var hero = game.Player;
            var field = CrossMountainBorder(game);
            WalkToWall(game);
            Assert.IsFalse(hero.CanMove(field, 27, 5));
            DrinkPhasing(game);
            Assert.IsTrue(hero.CanMove(field, 27, 5));
            for (int i = 0; i < 3; i++) Move(game, Directions.DtSouthEast);
            Assert.AreEqual(29, hero.PosX);
            Assert.AreEqual(7, hero.PosY);
            Assert.IsNull(hero.FindItem("Amulet_Ethereality"));
            Assert.Greater(hero.HPCur, 0);
            return ExchangeAndReturn(game, temporaryPhase: true);
        }

        private static void DeliverArm(NWGameSpace game)
        {
            var hero = game.Player;
            var arm = hero.FindItem("DwarvenArm");
            var village = game.GetField(GlobalVars.Layer_Midgard, 2, 2);
            OdinRoute.Walk(hero, village.GetLayerTileCoords(33, 11), askPassage: true);
            Assert.AreSame(village, hero.CurrentField);
            Assert.IsNull(hero.FindItem("Ring_Ashes"));
            Assert.AreEqual(1908, hero.Money);
            // Shop stock changes while approaching. Allow for outdoor waits
            // and another walk to the seller when Ashes becomes available.
            Console.WriteLine("Village on turn " + hero.Turn);
            var ashes = VillageShop.FindSupply(game, "Ring_Ashes", 450);
            VillageShop.Pay(hero, ashes);
            Assert.AreEqual(348, hero.Money);
            Console.WriteLine("Bought Ashes on turn {0}, money {1}", hero.Turn, hero.Money);
            CrossToTyr(game, arm, ashes);
        }

        internal static void CrossToTyr(NWGameSpace game, Item arm, Item ashes)
        {
            var hero = game.Player;
            Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Heat));
            VillageShop.Equip(game, ashes, true);
            Assert.Greater(hero.GetAbility(AbilityID.Resist_Heat), 0);
            var bridge = game.GetField(GlobalVars.Layer_Midgard, 1, 6);
            OdinRoute.Walk(hero, bridge.GetLayerTileCoords(46, 1), askPassage: true);
            Assert.AreSame(bridge, hero.CurrentField);
            Assert.IsFalse(game.BifrostCollapsed);
            Assert.IsTrue(ashes.InUse);
            Assert.AreSame(arm, hero.FindItem("DwarvenArm"));
            AssertArmQuest(game, QuestItemState.Founded);
            Move(game, Directions.DtNorth);
            Assert.IsTrue(game.BifrostCollapsed);
            Assert.AreEqual(GlobalVars.Land_Valhalla, hero.CurrentField.LandID);
            Console.WriteLine("Crossed Bifrost on turn " + hero.Turn);
            var tyr = game.FindCreature(GlobalVars.cid_Tyr);
            FieldPlay.Approach(game, tyr, 180, () => hero.FindItem("DwarvenArm") == null);
            if (hero.FindItem("DwarvenArm") != null) QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
            Assert.AreSame(arm, tyr.FindItem("DwarvenArm"));
            CheckDelivery(game);
        }

        internal static void CheckDelivery(NWGameSpace game)
        {
            var hero = game.Player;
            var tyr = game.FindCreature(GlobalVars.cid_Tyr);
            Assert.AreEqual(CreatureState.Alive, hero.State);
            Assert.AreEqual(GlobalVars.Land_Valhalla, hero.CurrentField.LandID);
            Assert.IsTrue(game.BifrostCollapsed);
            Assert.IsTrue(hero.FindItem("Ring_Ashes").InUse);
            Assert.IsNull(hero.FindItem("DwarvenArm"));
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(tyr, "DwarvenArm"));
            Assert.AreSame(tyr, tyr.FindItem("DwarvenArm").Owner);
            AssertArmQuest(game, QuestItemState.Completed);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        internal static void EnterArmoryAndTrade(NWGameSpace game, bool temporaryPhase)
        {
            var hero = game.Player;
            var payment = hero.FindItem("PlatinumAnvil");
            Move(game, Directions.DtNadir);
            var eitri = game.FindCreature(GlobalVars.cid_Eitri);
            Assert.AreSame(eitri.CurrentField, hero.CurrentField);
            if (temporaryPhase) WaitOutPhasing(game);
            FieldPlay.Approach(game, eitri, 100);
            var trade = Trade(eitri);
            Assert.IsTrue(DialogScript.Check(eitri, hero, trade.Condition));
            Assert.IsTrue(DialogScript.Check(eitri, hero, trade.Action));
            Assert.AreSame(payment, eitri.FindItem("PlatinumAnvil"));
            Assert.AreSame(eitri, payment.Owner);
            AssertArmQuest(game, QuestItemState.Founded);
            Assert.AreSame(hero, hero.FindItem("DwarvenArm").Owner);
            Console.WriteLine("Trade on turn " + hero.Turn);
        }

        private static NWGameSpace ExchangeAndReturn(NWGameSpace game, bool temporaryPhase)
        {
            var hero = game.Player;
            int hp = hero.HPCur;
            EnterArmoryAndTrade(game, temporaryPhase);
            game = Reload(game);
            hero = game.Player;
            QuestAcquisitionTests.WalkTo(hero, 17, 12, 120);
            if (temporaryPhase) {
                Assert.AreEqual(1, hero.GetAbility(AbilityID.Ab_Levitation));
                DrinkPhasing(game);
                Assert.IsNull(hero.FindItem("Potion_Phasing"));
            }
            Move(game, Directions.DtZenith);
            Assert.AreSame(game.GetField(GlobalVars.Layer_Midgard, 4, 6), hero.CurrentField);
            for (int i = 0; i < 3; i++) Move(game, Directions.DtNorthWest);
            Assert.AreEqual(26, hero.PosX);
            Assert.AreEqual(4, hero.PosY);
            foreach (int dir in new[] { Directions.DtNorthWest, Directions.DtWest, Directions.DtNorthWest,
                Directions.DtNorth, Directions.DtNorth, Directions.DtNorth }) Move(game, dir);
            Assert.AreSame(game.GetField(GlobalVars.Layer_Midgard, 4, 5), hero.CurrentField);
            if (!temporaryPhase) Assert.IsTrue(hero.FindItem("Amulet_Ethereality").InUse);
            Assert.IsTrue(hero.FindItem("Ring_Invisibility").InUse);
            Assert.AreSame(hero, hero.FindItem("DwarvenArm").Owner);
            Assert.IsNotNull(game.FindCreature(GlobalVars.cid_Eitri).FindItem("PlatinumAnvil"));
            Assert.IsNull(hero.FindItem("PlatinumAnvil"));
            Assert.AreEqual(hp, hero.HPCur);
            Assert.AreEqual(CreatureState.Alive, game.FindCreature(GlobalVars.cid_Uorik).State);
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "DwarvenArm"));
            Assert.IsNull(game.FindCreature(GlobalVars.cid_Eitri).FindItem("DwarvenArm"));
            AssertArmQuest(game, QuestItemState.Founded);
            Console.WriteLine("Returned on turn {0} with {1} HP", hero.Turn, hero.HPCur);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            return game;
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
