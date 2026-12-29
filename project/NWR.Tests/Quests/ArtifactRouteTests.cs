using System;
using System.Collections.Generic;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Database;
using NWR.Effects;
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
    public class ArtifactRouteTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

        private static void Act(NWGameSpace game, CreatureAction action, int argument)
        {
            int turn = game.Player.Turn;
            game.DoPlayerAction(action, argument);
            game.ProcessGameStep();
            Assert.AreEqual(CreatureState.Alive, game.Player.State, action.ToString());
            Assert.Greater(game.Player.Turn, turn, action.ToString());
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

        private static void Collect(Player player, Item item)
        {
            var field = player.CurrentField;
            Assert.AreEqual(item.Location, player.Location);
            Assert.IsNull(field.FindBuilding(item.PosX, item.PosY));
            Assert.IsTrue(player.CanTake(item, false));
            Act(player.Space, CreatureAction.caItemPickup, item.UID);
            Assert.AreSame(player, item.Owner);
            Assert.AreEqual(-1, field.Items.IndexOf(item));
        }

        private static Item CollectAt(Player player, string sign, int x, int y)
        {
            QuestAcquisitionTests.WalkTo(player, x, y);
            var items = player.CurrentField.Items;
            for (int i = 0; i < items.Count; i++) {
                var item = items[i];
                if (item.Entry.Sign != sign || !item.Location.Equals(player.Location)) continue;
                Collect(player, item);
                return item;
            }
            throw new InvalidOperationException("Missing " + sign + " at " + player.Location);
        }

        // Walk back from Thor to the Asgard stairs, then cross the bridges to the potions
        // and second wishing wand, using knowledge of the floor stock.
        private static void TravelToWell(NWGameSpace game)
        {
            Player player = game.Player;
            Assert.IsFalse(GlobalVars.Debug_Swim);
            Assert.IsFalse(GlobalVars.Debug_Fly);
            Assert.AreEqual(0, player.GetAbility(AbilityID.Ab_Swimming));
            Assert.AreEqual(GlobalVars.Layer_Asgard, player.LayerID);
            Act(game, CreatureAction.caItemRemove, player.FindItem("Ring_Invisibility").UID);
            Assert.IsNull(player.Effects.FindEffectByID(EffectID.eid_Invisibility));
            QuestAcquisitionTests.WalkTo(player, 40, 11);
            Act(game, CreatureAction.caMove, Directions.DtZenith);
            Assert.AreEqual(GlobalVars.Layer_GodsFortress, player.LayerID);
            QuestAcquisitionTests.WalkTo(player, 37, 5);
            QuestAcquisitionTests.WalkTo(player, 47, 5);

            var potions = new List<Item>();
            Item phase = null;
            var items = player.CurrentField.Items;
            for (int i = 0; i < items.Count; i++) {
                Item item = items[i];
                if (item.Entry.Sign == "Potion_Strength") potions.Add(item);
                if (item.Entry.Sign == "Potion_Phasing") phase = item;
            }
            Assert.AreEqual(13, potions.Count);
            Assert.AreEqual(18, player.Strength);
            foreach (Item potion in potions) {
                QuestAcquisitionTests.WalkTo(player, potion.PosX, potion.PosY);
                Collect(player, potion);
                int before = player.Strength;
                Act(game, CreatureAction.caItemUse, potion.UID);
                Assert.AreEqual(before + 1, player.Strength);
                Assert.IsNull(player.FindItem("Potion_Strength"));
            }
            Assert.IsNotNull(phase);
            QuestAcquisitionTests.WalkTo(player, phase.PosX, phase.PosY);
            Collect(player, phase);
            QuestAcquisitionTests.WalkTo(player, 47, 5);
            QuestAcquisitionTests.WalkTo(player, 60, 5);
            // The wand collected at (56,16) has only one charge left.
            QuestAcquisitionTests.WalkTo(player, 66, 16);
            Item wand = QuestAcquisitionTests.PickUpWand(player, 66, stage: false);
            QuestAcquisitionTests.Wish(player, wand, "potion of invulnerability", spendTurn: true);
            QuestAcquisitionTests.Wish(player, wand, "ring of ashes", spendTurn: true);
            Item ring = player.FindItem("Ring_Ashes");
            Assert.IsNotNull(ring);
            Act(game, CreatureAction.caItemWear, ring.UID);
            Assert.IsTrue(ring.InUse);
            Assert.IsFalse(player.HasAffect(EffectID.eid_Fire));

            RetrieveShip(game);
            FieldPlay.WalkToWell(game);
            Assert.IsFalse(game.TimeStop);
            // Renew protection before the fight and the return journey.
            QuestAcquisitionTests.Wish(player, wand, "potion of invulnerability", spendTurn: true);
            DrinkProtection(game);
        }

        private static void RetrieveShip(NWGameSpace game)
        {
            var player = game.Player;
            var items = player.CurrentField.Items;
            // Gather an extra wand and scrolls from the fortress before recalling to the village.
            Item reserve = CollectAt(player, "Wand_Wishing", 58, 16);
            Assert.AreEqual(2, reserve.Bonus);
            QuestAcquisitionTests.WalkTo(player, 60, 5);
            QuestAcquisitionTests.WalkTo(player, 37, 5);
            // Check the recall tile, then stock up on Traveling for random destinations.
            QuestAcquisitionTests.WalkTo(player, 40, 14);
            var scrolls = new List<Item>();
            for (int i = 0; i < items.Count; i++) {
                if (items[i].Entry.Sign == "Scroll_TimeStop" || items[i].Entry.Sign == "Scroll_Traveling")
                    scrolls.Add(items[i]);
            }
            foreach (var extra in scrolls) {
                QuestAcquisitionTests.WalkTo(player, extra.PosX, extra.PosY);
                Collect(player, extra);
            }
            Item scroll = CollectAt(player, "Scroll_Recall", 40, 14);
            Assert.IsNull(player.Memory.Find("RecallPos"));
            Act(game, CreatureAction.caItemUse, scroll.UID);
            Assert.IsNull(player.FindItem("Scroll_Recall"));
            Assert.AreEqual(GlobalVars.Land_Village, player.CurrentField.LandID);
            Console.WriteLine("Recalled to village at {0} on turn {1}", player.Location, player.Turn);
            Act(game, CreatureAction.caItemWear, player.FindItem("Ring_Invisibility").UID);
            DrinkProtection(game);
            FieldPlay.WalkToVortex(game);

            // The arrival island has no land route to Skidbladnir. The second random
            // destination on this seed is on the shore within two steps of the ship.
            var field = game.GetField(GlobalVars.Layer_Midgard, 5, 7);
            Assert.AreSame(field, player.CurrentField);
            var ship = (Item)field.Items.FindByCLSID(GlobalVars.iid_Skidbladnir);
            Assert.IsNotNull(ship);
            Assert.IsTrue(player.GetStep(ship.Location).IsEmpty);
            int copies = QuestAcquisitionTests.CountItems(player, "Scroll_Traveling");
            Assert.GreaterOrEqual(copies, 2);
            for (int i = 1; i <= 2; i++) {
                var previous = player.Location;
                Act(game, CreatureAction.caItemUse, player.FindItem("Scroll_Traveling").UID);
                Assert.AreEqual(copies - i, QuestAcquisitionTests.CountItems(player, "Scroll_Traveling"));
                Assert.AreSame(field, player.CurrentField);
                Assert.AreNotEqual(previous, player.Location);
                Console.WriteLine("Traveling to {0} on turn {1}", player.Location, player.Turn);
            }
            QuestAcquisitionTests.WalkTo(player, ship.PosX, ship.PosY);
            Assert.IsTrue(game.TimeStop);
            Collect(player, ship);
            Console.WriteLine("Collected Skidbladnir on turn {0}, strength {1}, charges across wands {2}",
                player.Turn, player.Strength, WishingCharges(player));
            for (int i = 0; i < 2; i++) {
                QuestAcquisitionTests.Wish(player, reserve, "potion of invulnerability", spendTurn: true);
                DrinkProtection(game);
            }
            Act(game, CreatureAction.caItemRemove, player.FindItem("Ring_Invisibility").UID);
        }

        private static void DrinkProtection(NWGameSpace game)
        {
            var player = game.Player;
            var protection = player.FindItem("Potion_Invulnerability");
            Assert.IsNotNull(protection);
            var effect = player.Effects.FindEffectByID(EffectID.eid_Invulnerable);
            int remaining = effect == null ? 0 : effect.Duration;
            Act(game, CreatureAction.caItemUse, protection.UID);
            Assert.IsNull(player.FindItem("Potion_Invulnerability"));
            effect = player.Effects.FindEffectByID(EffectID.eid_Invulnerable);
            Assert.IsNotNull(effect);
            Assert.Greater(effect.Duration, remaining);
            Console.WriteLine("Protection on turn {0} increased from {1} to {2} turns",
                player.Turn, remaining, effect.Duration);
        }

        // Guide pp. 3, 58. Both routes stage travel. Only the control gets
        // swimming, strength, temporary protection and a supplied sword.
        private static NWGameSpace RetrieveGjall(bool earnGear)
        {
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            int source = earnGear ? TravelTests.ForestRoute("Viking", Slot) : Slot;
            NWGameSpace game = HarnessBootstrap.Init(Root);
            game.LoadGame(source);
            if (earnGear) game = QuestAcquisitionTests.DeliverHammer(game);
            Player player = game.Player;
            int id = GlobalVars.iid_Gjall;
            NWCreature aspenth = game.FindCreature(GlobalVars.cid_Aspenth);
            Assert.IsNotNull(aspenth);
            NWField well = aspenth.CurrentField;
            Assert.AreEqual(GlobalVars.Land_MimerWell, well.LandID);
            Item horn = (Item)aspenth.Items.FindByCLSID(id);
            Assert.IsNotNull(horn);
            Assert.AreEqual(QuestItemState.None, game.CheckQuestItem(id, GlobalVars.cid_Heimdall));

            Gate entrance = game.MimerWellEntrance;
            Assert.IsNotNull(entrance);
            if (earnGear) {
                TravelToWell(game);
                Act(game, CreatureAction.caItemUse, player.FindItem("Potion_Phasing").UID);
                Assert.IsNull(player.FindItem("Potion_Phasing"));
                Assert.IsNotNull(player.Effects.FindEffectByID(EffectID.eid_Phase));
            } else {
                player.SetAbility(AbilityID.Ab_Swimming, 100);
                player.Strength = 55;
                player.AddEffect(EffectID.eid_Invulnerable, ItemState.is_Normal, EffectAction.ea_Persistent, 40, "");
                player.TransferTo(GlobalVars.Layer_Midgard, 5, 2,
                    entrance.PosX, entrance.PosY, StaticData.MapArea, true, false);
            }
            Act(game, CreatureAction.caMove, Directions.DtNadir);
            Assert.AreSame(well, player.CurrentField);
            if (earnGear) {
                int launch = Directions.DtNone;
                for (int dir = Directions.DtFlatFirst; dir <= Directions.DtFlatLast; dir++) {
                    int x = player.PosX + Directions.Data[dir].DX;
                    int y = player.PosY + Directions.Data[dir].DY;
                    if (well.GetTile(x, y).BackBase == PlaceID.pid_Water && well.FindCreature(x, y) == null) {
                        launch = dir;
                        break;
                    }
                }
                Assert.AreNotEqual(Directions.DtNone, launch);
                TravelTests.LaunchShip(game, launch);
                // Phasing allows movement into rock and reduces accuracy. Wait aboard until solid.
                int launchTurn = player.Turn;
                while (player.Effects.FindEffectByID(EffectID.eid_Phase) != null) {
                    Assert.Less(player.Turn - launchTurn, 35);
                    Act(game, CreatureAction.caWait, 0);
                }
                Assert.IsTrue(player.Sail);
                FieldPlay.Approach(game, aspenth, 12);
            }
            int direction = Directions.GetDirByCoords(player.PosX, player.PosY, aspenth.PosX, aspenth.PosY);

            Item mace = player.PrimaryWeapon;
            Assert.IsNotNull(mace);
            Assert.IsFalse(mace.Entry.Flags.Contains(ItemFlags.if_MagicWeapon));
            int hp = aspenth.HPCur;
            Act(game, CreatureAction.caAttackMelee, direction);
            Assert.AreEqual(hp, aspenth.HPCur);
            CollectionAssert.Contains(((TestHost)GlobalVars.nwrHost).Messages,
                BaseLocale.GetStr(RS.rs_ThisCreatureCanOnlyBeHitWithMagicalWeapons));

            Item sword = earnGear ? player.FindItem("DemonBane") : TestWorld.SpawnItem(player, "Runesword", 1, true);
            Assert.IsNotNull(sword);
            Assert.IsTrue(sword.Entry.Flags.Contains(ItemFlags.if_MagicWeapon));
            Act(game, CreatureAction.caItemRemove, mace.UID);
            Act(game, CreatureAction.caItemWear, sword.UID);
            Assert.AreSame(sword, player.PrimaryWeapon);
            // At strength 31, landing a hit can take several swings. Follow Aspenth as he swims.
            int budget = earnGear ? 120 : 20;
            for (int i = 0; i < budget && aspenth.State != CreatureState.Dead; i++) {
                FieldPlay.Approach(game, aspenth, 8);
                direction = Directions.GetDirByCoords(player.PosX, player.PosY, aspenth.PosX, aspenth.PosY);
                Assert.AreSame(aspenth, well.FindCreature(player.PosX + Directions.Data[direction].DX,
                    player.PosY + Directions.Data[direction].DY));
                Act(game, CreatureAction.caAttackMelee, direction);
            }
            Assert.AreEqual(CreatureState.Dead, aspenth.State);
            Assert.AreSame(player, aspenth.LastAttacker);
            Console.WriteLine("Defeated Aspenth with {0}, strength {1}, turn {2}", sword.Entry.Sign, player.Strength, player.Turn);
            Assert.AreSame(horn, well.Items.FindByCLSID(id));
            Act(game, CreatureAction.caMove, direction);
            Assert.AreEqual(horn.PosX, player.PosX);
            Assert.AreEqual(horn.PosY, player.PosY);
            Act(game, CreatureAction.caItemPickup, horn.UID);
            Console.WriteLine("Picked up Gjall on turn {0}, sailing {1}", player.Turn, player.Sail);
            Assert.AreSame(horn, player.Items.FindByCLSID(id));
            Assert.IsNull(well.Items.FindByCLSID(id));

            if (earnGear) Assert.IsTrue(player.Sail);
            Assert.IsFalse(game.IsRagnarok);
            Assert.AreEqual(QuestItemState.Founded, game.CheckQuestItem(id, GlobalVars.cid_Heimdall));
            return game;
        }

        [Test]
        public void PlayerSoundsGjall_RagnarokPersistsWithoutHandIn()
        {
            using (new SeededEngine(58)) {
                NWGameSpace game = RetrieveGjall(earnGear: false);
                int id = GlobalVars.iid_Gjall;
                Item horn = (Item)game.Player.Items.FindByCLSID(id);
                Act(game, CreatureAction.caItemUse, horn.UID);
                Assert.IsTrue(game.IsRagnarok);
                Assert.AreEqual(QuestItemState.Founded, game.CheckQuestItem(id, GlobalVars.cid_Heimdall));

                game = Reload(game);
                Assert.AreEqual(QuestItemState.Founded, game.CheckQuestItem(id, GlobalVars.cid_Heimdall));
                Assert.IsTrue(game.IsRagnarok, "the player sounded Gjall without delivering it");
            }
        }

        private static int WishingCharges(Player player)
        {
            int charges = 0;
            for (int i = 0; i < player.Items.Count; i++) {
                if (player.Items[i].Entry.Sign == "Wand_Wishing") charges += player.Items[i].Bonus;
            }
            return charges;
        }

        [Test]
        public void EarnDemonBane_DeliverMjollnir_SailForGjallAndWinAfterTwoDeliveries()
        {
            using (new SeededEngine(58)) {
                NWGameSpace game = Reload(RetrieveGjall(earnGear: true));
                int id = GlobalVars.iid_Gjall;
                Player player = game.Player;
                Assert.AreEqual("DemonBane", player.PrimaryWeapon.Entry.Sign);
                Assert.AreEqual(QuestItemState.Founded, game.CheckQuestItem(id, GlobalVars.cid_Heimdall));
                Item horn = (Item)player.Items.FindByCLSID(id);
                Assert.IsNotNull(horn);
                Assert.IsTrue(player.Sail);
                Assert.AreEqual(0, player.GetAbility(AbilityID.Ab_Swimming));
                Assert.AreEqual(31, player.Strength);
                Assert.IsNotNull(player.FindItem("Skidbladnir"));
                Assert.AreEqual(1150, player.Money);
                Assert.AreEqual(2, WishingCharges(player));
                Assert.AreEqual(QuestItemState.Completed, game.CheckQuestItem(GlobalVars.iid_Mjollnir, GlobalVars.cid_Thor));
                Act(game, CreatureAction.caMove, Directions.DtZenith);
                Assert.IsFalse(player.Sail);
                Assert.AreEqual(GlobalVars.Land_MimerRealm, player.CurrentField.LandID);
                Assert.AreEqual(game.MimerWellEntrance.Location, player.Location);
                NWCreature heimdall = game.FindCreature(GlobalVars.cid_Heimdall);
                Assert.IsNotNull(heimdall);
                NWField bridge = heimdall.CurrentField;
                Assert.AreEqual(GlobalVars.Land_Bifrost, bridge.LandID);
                Assert.IsTrue(player.FindItem("Ring_Ashes").InUse);
                Assert.IsFalse(player.HasAffect(EffectID.eid_Fire));
                Assert.IsFalse(game.IsRagnarok);
                Act(game, CreatureAction.caItemWear, player.FindItem("Ring_Invisibility").UID);
                Assert.IsNotNull(player.Effects.FindEffectByID(EffectID.eid_Invisibility));
                for (int remaining = 2; remaining > 0; remaining--) {
                    // A spent wand can still be the first one in the pack.
                    Item wand = null;
                    for (int i = 0; i < player.Items.Count; i++) {
                        Item item = player.Items[i];
                        if (item.Entry.Sign == "Wand_Wishing" && item.Bonus > 0) wand = item;
                    }
                    Assert.IsNotNull(wand);
                    QuestAcquisitionTests.Wish(player, wand, "potion of invulnerability", spendTurn: true);
                    DrinkProtection(game);
                    Assert.AreEqual(remaining - 1, WishingCharges(player));
                }
                FieldPlay.ReachHeimdall(game, heimdall);
                Assert.AreSame(heimdall, horn.Owner);
                Assert.AreSame(horn, heimdall.Items.FindByCLSID(id));
                Assert.IsNull(player.Items.FindByCLSID(id));
                Assert.IsTrue(game.IsRagnarok);
                Console.WriteLine("Delivered Gjall to Heimdall on turn {0}, HP {1}", player.Turn, player.HPCur);
                game = Reload(game);
                Assert.AreEqual("DemonBane", game.Player.PrimaryWeapon.Entry.Sign);
                Assert.AreEqual(QuestItemState.Completed, game.CheckQuestItem(id, GlobalVars.cid_Heimdall));
                Assert.AreEqual(QuestItemState.Completed, game.CheckQuestItem(GlobalVars.iid_Mjollnir, GlobalVars.cid_Thor));
                Assert.IsTrue(game.IsRagnarok, "sounding Gjall should survive a fresh reload");
                heimdall = game.FindCreature(GlobalVars.cid_Heimdall);
                Assert.IsNull(game.Player.Items.FindByCLSID(id));
                var delivered = heimdall.Items.FindByCLSID(id);
                Assert.IsNotNull(delivered);
                Assert.AreSame(heimdall, delivered.Owner);
                Assert.AreEqual(0, WishingCharges(game.Player));
                CombinedDeliveryTests.WaitForVictory(game, "Two deliveries");
            }
        }
    }
}
