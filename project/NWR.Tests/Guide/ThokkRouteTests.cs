using System;
using System.Collections.Generic;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using ZRLib.Core;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class ThokkRouteTests
    {
        [Test]
        public void Viking_CapturesThokkWalksHomeAndDeliversHerSoulToHela()
        {
            RunViking(queued: false);
        }

        [Test]
        public void QueuedReactions_MatchTouchThroughBaldersRelease()
        {
            RunViking(queued: true);
        }

        private static void RunViking(bool queued)
        {
            const int slot = SaveLoadScenarios.TestSlot;
            using var seed = new SeededEngine(57);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", slot);
            using var game = TravelTests.Load(slot);
            ((TestHost)GlobalVars.nwrHost).ForwardQueuedEvents = queued;
            using var route = queued ? VikingReplay.AfterStartup() : null;
            var hero = game.Player;
            var home = hero.CurrentField.GetLayerTileCoords(hero.Location);
            var thokk = game.FindCreature(GlobalVars.cid_Thokk);
            Assert.AreSame(game.GetField(GlobalVars.Layer_Midgard, 4, 4), thokk.CurrentField);
            Assert.AreEqual("Viking", hero.Entry.Sign);
            foreach (var sign in new[] { "LeatherArmor", "Mace", "Ring_SoulTrapping" })
                Assert.IsTrue(hero.FindItem(sign).InUse, sign);
            Assert.AreEqual(0, hero.FindItem("Ring_SoulTrapping").Bonus);

            // Use known positions, but let Thokk roam. A neutral creature's
            // occupied square need not be walkable. Approach a neighbor instead.
            while (thokk.State == CreatureState.Alive) {
                Assert.Less(hero.Turn, 350, "Could not defeat Thokk");
                if (hero.CurrentField == thokk.CurrentField && hero.IsNear(thokk.Location)) {
                    Act(game, CreatureAction.caAttackMelee,
                        Directions.GetDirByCoords(hero.PosX, hero.PosY, thokk.PosX, thokk.PosY));
                } else {
                    int dir = StepToNeighbor(hero, thokk);
                    Assert.AreNotEqual(Directions.DtNone, dir);
                    Act(game, CreatureAction.caMove, dir);
                }
            }
            Assert.AreEqual(CreatureState.Dead, thokk.State);
            Assert.AreSame(hero, thokk.LastAttacker);
            Assert.IsTrue(game.ThokkRemovalPending);
            int won = hero.Turn;
            if (queued) Assert.AreEqual(VikingReplay.Capture, won);
            game.SaveGame(slot);
            game.LoadGame(slot);
            hero = game.Player;
            Assert.AreEqual(won, hero.Turn);
            Assert.IsTrue(game.ThokkRemovalPending);
            var ring = hero.FindItem("Ring_SoulTrapping");
            Assert.AreEqual(GlobalVars.cid_Thokk, ring.Bonus);
            Act(game, CreatureAction.caItemRemove, ring.UID);
            Assert.IsFalse(game.ThokkRemovalPending);
            Assert.IsFalse(ring.InUse);
            OdinRoute.Walk(hero, home, askPassage: true);
            if (queued) Assert.AreEqual(VikingReplay.Home, hero.Turn);
            // Touch seeds the merchant rotation before restoring at home.
            using var village = queued ? new SeededEngine(3) : null;
            game.SaveGame(slot);
            game.LoadGame(slot);
            hero = game.Player;
            Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
            Assert.AreEqual(home, hero.CurrentField.GetLayerTileCoords(hero.Location));
            Assert.AreEqual(1, CountItems(hero, "Ring_SoulTrapping"));
            ring = hero.FindItem("Ring_SoulTrapping");
            Assert.AreSame(hero, ring.Owner);
            Assert.IsFalse(ring.InUse);
            Assert.AreEqual(GlobalVars.cid_Thokk, ring.Bonus);
            Assert.IsNull(game.FindCreature(GlobalVars.cid_Balder));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            Console.WriteLine($"Captured Thokk on turn {won}, home on turn {hero.Turn} with {hero.HPCur} HP");
            DeliverSoul(game, queued);
            if (queued) {
                Assert.AreEqual(VikingReplay.Balder, game.Player.Turn);
                return;
            }

            // Keep the original six deliveries including the race to cure
            // Fever on returning from Tyr. Touch returns healthy instead.
            DeliverMimmingAndReturn(game);
            DeliverArmAndReturn(game);
            DeliverHammerAndReturn(game);
            DeliverSpearAndReturn(game);
            DeliverHornAndWin(game);
        }

        private static void DeliverSoul(NWGameSpace game, bool queued)
        {
            // Use the same Viking and world. Confused Traveling can reach
            // other layers. Select two landing rolls, keeping all inhabitants.
            var hero = game.Player;
            Assert.AreEqual(1000, hero.Money);
            using (queued ? null : new SeededEngine(2))
                VillageShop.Pay(hero, VillageShop.FindSupply(game, "Potion_Mead", 160));
            Assert.AreEqual(940, hero.Money);
            if (queued) Assert.AreEqual(VikingReplay.Mead, hero.Turn);
            using var hunt = new SeededEngine(58);
            var forest = game.GetField(GlobalVars.Layer_Midgard, 2, 3);
            var kobold = (NWCreature)(queued ? forest.FindCreature(62, 3) : forest.FindCreature(64, 13));
            Assert.IsNotNull(kobold);
            Assert.AreEqual("Kobold", kobold.Entry.Sign);
            var scroll = kobold.FindItem("Scroll_Traveling");
            Assert.IsNotNull(scroll);
            HuntForLoot(game, kobold);
            Assert.AreSame(forest, scroll.Owner);
            WalkTo(hero, scroll.PosX, scroll.PosY);
            Collect(hero, scroll);
            Assert.AreEqual(GlobalVars.cid_Thokk, hero.FindItem("Ring_SoulTrapping").Bonus);
            TravelConfused(game, 393, GlobalVars.Layer_Asgard);
            Act(game, CreatureAction.caItemUse, hero.FindItem("Potion_Curing").UID);
            Assert.IsFalse(hero.Confused);
            WalkTo(hero, 40, 11, 90);
            Act(game, CreatureAction.caMove, Directions.DtZenith);
            Assert.AreEqual(GlobalVars.Layer_GodsFortress, hero.LayerID);
            if (queued) Assert.AreEqual(VikingReplay.Fortress, hero.Turn);
            Console.WriteLine($"Reached the fortress on turn {hero.Turn} with {hero.HPCur} HP");

            // Collect fortress supplies and spend three charges from the
            // four-charge wand. Keep the original village checkpoint intact.
            CollectAt(hero, "Scroll_Traveling", 35, 14);
            WalkTo(hero, 37, 5);
            WalkTo(hero, 47, 5);
            CollectAt(hero, "Potion_Curing", 44, 14);
            WalkTo(hero, 47, 5);
            WalkTo(hero, 60, 5);
            WalkTo(hero, 56, 16);
            var wand = PickUpWand(hero, 56, stage: false);
            Wish(hero, wand, "ring of insulation", spendTurn: true);
            Wish(hero, wand, "mead", spendTurn: true);
            Wish(hero, wand, "potion of invulnerability", spendTurn: true);
            Assert.AreEqual(1, wand.Bonus);
            Act(game, CreatureAction.caItemWear, hero.FindItem("Ring_Insulation").UID);
            Assert.Greater(hero.GetAbility(AbilityID.Resist_Cold), 0);
            DrinkProtection(game);
            Assert.IsNull(game.FindCreature(GlobalVars.cid_Balder));
            TravelConfused(game, 368, GlobalVars.Layer_Niflheim);
            Assert.AreSame(game.FindCreature(GlobalVars.cid_Hela).CurrentField, hero.CurrentField);
            Console.WriteLine($"Reached Hela's field on turn {hero.Turn} at {hero.Location}");
            Assert.AreEqual(GlobalVars.cid_Thokk, hero.FindItem("Ring_SoulTrapping").Bonus);
            Assert.IsNull(game.FindCreature(GlobalVars.cid_Balder));
            Act(game, CreatureAction.caItemUse, hero.FindItem("Potion_Curing").UID);
            Assert.IsFalse(hero.Confused);
            CheckSoulDelivery(game, GlobalVars.cid_Thokk, accepted: true);
            int delivered = hero.Turn;
            game.SaveGame(9);
            game.LoadGame(9);
            Assert.AreEqual(delivered, game.Player.Turn);
            Assert.AreEqual(CreatureState.Alive, game.Player.State);
            Assert.AreEqual(940, game.Player.Money);
            Assert.AreEqual(1, game.Player.FindItem("Wand_Wishing").Bonus);
            CheckSoulDelivery(game, GlobalVars.cid_Thokk, accepted: true);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            Console.WriteLine($"Balder free on turn {delivered}, Viking has {game.Player.HPCur} HP");
        }

        private static void DeliverMimmingAndReturn(NWGameSpace game)
        {
            using var route = new SeededEngine(58);
            var hero = game.Player;
            var wand = hero.FindItem("Wand_Wishing");
            Assert.AreEqual(0, hero.GetAbility(AbilityID.Ab_MusicalAcuity));
            Wish(hero, wand, "glass ocarina", spendTurn: true);
            Assert.AreEqual(0, wand.Bonus);
            var instrument = hero.FindItem("GlassOcarina");
            Act(game, CreatureAction.caItemUse, instrument.UID);
            // An untrained first performance in Niflheim stays in Niflheim.
            Assert.AreEqual(GlobalVars.Layer_Niflheim, hero.LayerID);
            Assert.AreEqual(1, hero.GetAbility(AbilityID.Ab_MusicalAcuity));

            Play(game, GlobalVars.Land_GodsFortress, 43);
            PrepareForGymir(game);
            Play(game, GlobalVars.Land_Forest, 123);
            Assert.AreSame(game.GetField(GlobalVars.Layer_Midgard, 4, 4), hero.CurrentField);
            RecoverMimming(game);
            Play(game, GlobalVars.Land_Valhalla, 47);
            var freyr = game.FindCreature(GlobalVars.cid_Freyr);
            var sword = hero.FindItem("Mimming");
            FieldPlay.Approach(game, freyr, 90, () => hero.FindItem("Mimming") == null);
            // Freyr must have a turn to accept the sword.
            int waited = hero.Turn;
            while (game.TimeStop) {
                Assert.Less(hero.Turn - waited, 80);
                Act(game, CreatureAction.caWait, 0);
            }
            if (hero.FindItem("Mimming") != null) Act(game, CreatureAction.caWait, 0);
            Assert.AreSame(sword, freyr.FindItem("Mimming"));
            Console.WriteLine($"Freyr took Mimming on turn {hero.Turn}");
            ReturnHomeAndReload(game, 10);
            Console.WriteLine($"Home with both deliveries complete on turn {game.Player.Turn}, {game.Player.HPCur} HP");
        }

        private static void DeliverArmAndReturn(NWGameSpace game)
        {
            using var route = new SeededEngine(58);
            var hero = game.Player;
            EitriRouteTests.AssertArmQuest(game, QuestItemState.None);
            Play(game, GlobalVars.Land_GodsFortress, 43);
            var wand = hero.FindItem("Wand_Wishing");
            void RechargeAndWish(int x, int y, string name)
            {
                Assert.AreEqual(0, wand.Bonus);
                var scroll = CollectAt(hero, "Scroll_Recharging", x, y);
                FieldPlay.UseScrollOn(game, scroll, EffectID.eid_Recharging, wand);
                Assert.AreEqual(1, wand.Bonus);
                Wish(hero, wand, name, spendTurn: true);
                Assert.AreEqual(0, wand.Bonus);
            }

            // Wish for the finished anvil explicitly, spending one recharge.
            RechargeAndWish(35, 14, "platinum anvil");
            var payment = hero.FindItem("PlatinumAnvil");
            Assert.IsNotNull(payment);
            RechargeAndWish(36, 15, "ring of invisibility");
            VillageShop.Equip(game, hero.FindItem("Ring_Invisibility"), true);
            WalkTo(hero, 37, 5);
            WalkTo(hero, 47, 5);
            CollectAt(hero, "Potion_Phasing", 45, 14);

            // Keep the Levitation lesson from the trip to Gymir. Only the
            // enclosure around the Armory stairs needs a dose of Phasing.
            Play(game, GlobalVars.Land_Forest, 123);
            Assert.AreSame(game.GetField(GlobalVars.Layer_Midgard, 4, 4), hero.CurrentField);
            Assert.AreEqual(1, hero.GetAbility(AbilityID.Ab_Levitation));
            var north = game.GetField(GlobalVars.Layer_Midgard, 4, 5);
            OdinRoute.Walk(hero, north.GetLayerTileCoords(23, 17));
            Act(game, CreatureAction.caMove, Directions.DtSouth);
            Assert.AreSame(game.GetField(GlobalVars.Layer_Midgard, 4, 6), hero.CurrentField);
            EitriRouteTests.WalkToWall(game);
            Assert.IsFalse(hero.CanMove(hero.CurrentField, 27, 5));
            EitriRouteTests.DrinkPhasing(game);
            for (int i = 0; i < 3; i++) Act(game, CreatureAction.caMove, Directions.DtSouthEast);
            Assert.IsTrue(hero.Location.Equals(29, 7));
            EitriRouteTests.EnterArmoryAndTrade(game, temporaryPhase: true);
            var arm = hero.FindItem("DwarvenArm");
            Assert.AreSame(payment, game.FindCreature(GlobalVars.cid_Eitri).FindItem("PlatinumAnvil"));

            Play(game, GlobalVars.Land_Valhalla, 47);
            var tyr = game.FindCreature(GlobalVars.cid_Tyr);
            FieldPlay.Approach(game, tyr, 90, () => hero.FindItem("DwarvenArm") == null);
            if (hero.FindItem("DwarvenArm") != null) Act(game, CreatureAction.caWait, 0);
            Assert.AreSame(arm, tyr.FindItem("DwarvenArm"));
            Console.WriteLine($"Tyr took the Dwarven Arm on turn {hero.Turn}");
            ReturnHomeAndReload(game, 11);
            CheckArmDelivery(game);
            Console.WriteLine($"Home with three deliveries complete on turn {game.Player.Turn}, {game.Player.HPCur} HP");
        }

        private static void CheckArmDelivery(NWGameSpace game)
        {
            var hero = game.Player;
            var tyr = game.FindCreature(GlobalVars.cid_Tyr);
            var eitri = game.FindCreature(GlobalVars.cid_Eitri);
            Assert.AreEqual(1, CountItems(tyr, "DwarvenArm"));
            Assert.AreSame(tyr, tyr.FindItem("DwarvenArm").Owner);
            Assert.IsNull(eitri.FindItem("DwarvenArm"));
            Assert.AreEqual(1, CountItems(eitri, "PlatinumAnvil"));
            Assert.AreSame(eitri, eitri.FindItem("PlatinumAnvil").Owner);
            Assert.IsTrue(hero.FindItem("Ring_Invisibility").InUse);
            foreach (string sign in new[] { "DwarvenArm", "Anvil", "PlatinumAnvil", "Scroll_Recharging", "Scroll_Enchantment" })
                Assert.IsNull(hero.FindItem(sign), sign);
            EitriRouteTests.AssertArmQuest(game, QuestItemState.Completed);
        }

        private static void DeliverHammerAndReturn(NWGameSpace game)
        {
            using var route = new SeededEngine(58);
            var hero = game.Player;
            Play(game, GlobalVars.Land_GodsFortress, 43);
            // Fever carried through the last reload would kill the Viking before
            // the first Eye wish. Reach a remaining cure while there is time.
            var fever = hero.Effects.FindEffectByID(EffectID.eid_Fever);
            Assert.IsNotNull(fever);
            int deadline = hero.Turn + fever.Duration;
            WalkTo(hero, 37, 5);
            WalkTo(hero, 47, 5);
            var cure = CollectAt(hero, "Potion_Curing", 46, 14);
            Act(game, CreatureAction.caItemUse, cure.UID);
            Assert.Less(hero.Turn, deadline);
            Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Fever));
            Console.WriteLine($"Cured Fever on turn {hero.Turn}, deadline {deadline}");
            // Take a second bottle from the same tile for the next infection.
            CollectAt(hero, "Potion_Curing", 46, 14);

            WalkTo(hero, 47, 5);
            WalkTo(hero, 37, 5);
            var sale = CollectAt(hero, "Scroll_Enchantment", 33, 14);
            CollectAt(hero, "Scroll_Traveling", 37, 14);
            CollectAt(hero, "Scroll_Blessing", 40, 14);
            var transport = CollectAt(hero, "Scroll_Transport", 38, 14);
            var wand = hero.FindItem("Wand_Wishing");
            Assert.AreEqual(0, wand.Bonus);
            void Charge(int x, int y)
            {
                int before = wand.Bonus;
                var scroll = CollectAt(hero, "Scroll_Recharging", x, y);
                FieldPlay.UseScrollOn(game, scroll, EffectID.eid_Recharging, wand);
                Assert.AreEqual(before + 1, wand.Bonus);
            }
            Charge(38, 15);
            Charge(36, 16);
            Charge(37, 16);
            Charge(39, 16);
            Act(game, CreatureAction.caItemUse, transport.UID);
            Assert.AreEqual(GlobalVars.Field_Bazaar, hero.CurrentField.EntryID);
            WalkTo(hero, 11, 3, 100);
            BazaarTests.BuyEyes(game, sale, startingGold: 940);
            Assert.AreEqual(1090, hero.Money);
            for (int i = 4; i <= 5; i++) {
                Wish(hero, wand, "amulet of Sertrud Eye", spendTurn: true);
                Assert.AreEqual(i, CountItems(hero, "Amulet_SertrudEye"));
            }
            for (int i = 0; i < 2; i++) {
                Wish(hero, wand, "potion of invulnerability", spendTurn: true);
                DrinkProtection(game);
            }
            Assert.AreEqual(0, wand.Bonus);
            LeaveBazaar(game);
            SolvePits(game, checkQuickening: false, checkpoint: 12);
            hero = game.Player;
            var hammer = hero.FindItem("Mjollnir");
            Play(game, GlobalVars.Land_Valhalla, 47);
            var thor = game.FindCreature(GlobalVars.cid_Thor);
            FieldPlay.Approach(game, thor, 72, () => hammer.Owner == thor);
            if (hammer.Owner == hero) Act(game, CreatureAction.caWait, 0);
            Assert.AreSame(thor, hammer.Owner);
            Assert.IsTrue(hammer.InUse);
            Console.WriteLine($"Thor took Mjollnir on turn {hero.Turn}");
            Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Fever));
            Act(game, CreatureAction.caItemUse, hero.FindItem("Potion_Curing").UID);
            Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Fever));

            ReturnHomeAndReload(game, 13, coins: 1090);
            CheckHammerDelivery(game);
            Console.WriteLine($"Home with four deliveries complete on turn {game.Player.Turn}, {game.Player.HPCur} HP");
        }

        private static void CheckHammerDelivery(NWGameSpace game)
        {
            CheckArmDelivery(game);
            var hero = game.Player;
            var thor = game.FindCreature(GlobalVars.cid_Thor);
            Assert.AreEqual(1, CountItems(thor, "Mjollnir"));
            Assert.AreSame(thor, thor.FindItem("Mjollnir").Owner);
            Assert.AreEqual(QuestItemState.Completed, game.CheckQuestItem(GlobalVars.iid_Mjollnir, GlobalVars.cid_Thor));
            Assert.IsTrue(QuestValidationTests.RequireQuest(game, GlobalVars.iid_Mjollnir).IsComplete);
            foreach (string sign in new[] { "Mjollnir", "Amulet_SertrudEye", "Scroll_Transport", "Scroll_Traveling", "Potion_Curing", "Potion_Invulnerability" })
                Assert.IsNull(hero.FindItem(sign), sign);
            Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Fever));
        }

        private static void DeliverSpearAndReturn(NWGameSpace game)
        {
            using var route = new SeededEngine(58);
            var hero = game.Player;
            Play(game, GlobalVars.Land_GodsFortress, 43);
            WalkTo(hero, 37, 5);
            WalkTo(hero, 47, 5);
            CollectAt(hero, "Potion_Phasing", 47, 14);

            // Reverse the Temple escape route through the Bazaar's west wall.
            Play(game, GlobalVars.Land_Bazaar, 11);
            Assert.IsTrue(hero.Location.Equals(3, 8));
            using (new SeededEngine(10)) EitriRouteTests.DrinkPhasing(game);
            for (int step = 0; step < 18; step++)
                Act(game, CreatureAction.caMove, Directions.DtWest);
            Assert.AreSame(game.GetField(GlobalVars.Layer_Svartalfheim3, 1, 2), hero.CurrentField);
            Assert.IsTrue(hero.Location.Equals(61, 8));
            Assert.AreEqual(PlaceID.pid_Undefined, hero.CurrentField.GetTile(61, 8).ForeBase);
            Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Phase));

            SacrificeRouteTests.Resolve(game, GlobalVars.cid_Ketill, RS.rs_Ketill_DrownHim, false);
            SacrificeRouteTests.Resolve(game, GlobalVars.cid_Agnar, RS.rs_Agnar_KickOutStump, false);
            SacrificeRouteTests.Resolve(game, GlobalVars.cid_Haddingr, RS.rs_Haddingr_TwistSpear, true);
            var spear = CollectAt(hero, "Gungnir", hero.PosX, hero.PosY);
            Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Phase));
            Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Invulnerable));
            OdinRoute.CheckSpear(game, delivered: false, crossedBridge: false);

            Play(game, GlobalVars.Land_Valhalla, 47);
            var odin = game.FindCreature(GlobalVars.cid_Odin);
            FieldPlay.Approach(game, odin, 90, () => spear.Owner == odin, allowOccupied: true);
            if (spear.Owner == hero) Act(game, CreatureAction.caWait, 0);
            Assert.AreSame(odin, spear.Owner);
            Console.WriteLine($"Odin took Gungnir on turn {hero.Turn}");

            ReturnHomeAndReload(game, 14, coins: 1090);
            CheckHammerDelivery(game);
            OdinRoute.CheckSpear(game, delivered: true, crossedBridge: false);
            Console.WriteLine($"Home with five deliveries complete on turn {game.Player.Turn}, {game.Player.HPCur} HP");
        }

        private static int StepToNeighbor(Player hero, NWCreature target)
        {
            var goal = target.CurrentField.GetLayerTileCoords(target.Location);
            return FieldPlay.StepTowards(hero, goal,
                (x, y) => Math.Abs(x - goal.X) <= 1 && Math.Abs(y - goal.Y) <= 1 ? 0 : -1,
                askPassage: true);
        }

        private static Item RetrieveHorn(NWGameSpace game)
        {
            var hero = game.Player;
            Play(game, GlobalVars.Land_GodsFortress, 43);
            WalkTo(hero, 37, 5);
            WalkTo(hero, 60, 5);
            var wand = CollectAt(hero, "Wand_Death", 65, 16);
            Assert.AreEqual(9, wand.Bonus);

            Play(game, GlobalVars.Land_Forest, 123);
            var realm = game.GetField(GlobalVars.Layer_Midgard, 5, 2);
            var gate = game.MimerWellEntrance;
            OdinRoute.Walk(hero, realm.GetLayerTileCoords(gate.Location), askPassage: true);
            Act(game, CreatureAction.caMove, Directions.DtNadir);
            var aspenth = game.FindCreature(GlobalVars.cid_Aspenth);
            Assert.AreSame(aspenth.CurrentField, hero.CurrentField);
            Assert.AreEqual(GlobalVars.Layer_MimerWell, hero.LayerID);
            Assert.AreEqual(1, hero.GetAbility(AbilityID.Ab_Levitation));
            Assert.AreEqual(0, hero.GetAbility(AbilityID.Ab_Swimming));
            Assert.IsFalse(hero.Sail);
            var horn = aspenth.FindItem("Gjall");
            Assert.IsNotNull(horn);

            // The first diagonal is blocked. Round the rocks while Aspenth swims.
            foreach (int dir in new[] { Directions.DtSouth, Directions.DtSouthEast,
                        Directions.DtEast, Directions.DtEast, Directions.DtEast, Directions.DtSouth })
                Act(game, CreatureAction.caMove, dir);
            Assert.IsTrue(hero.Location.Equals(45, 8));
            Assert.IsTrue(aspenth.Location.Equals(42, 11));
            Assert.IsTrue(hero.CheckVisible(aspenth));
            var host = (TestHost)GlobalVars.nwrHost;
            int before = hero.Turn;
            game.DoPlayerAction(CreatureAction.caItemUse, wand.UID);
            Assert.AreSame(wand, host.PendingTarget.Source);
            host.AnswerDirection(Directions.DtSouthWest);
            game.ProcessGameStep();
            Assert.AreEqual(before + 1, hero.Turn);
            Assert.AreEqual(8, wand.Bonus);
            Assert.AreEqual(CreatureState.Dead, aspenth.State);
            Assert.AreSame(hero, aspenth.LastAttacker);
            Assert.AreSame(hero.CurrentField, horn.Owner);
            Console.WriteLine($"Defeated Aspenth with the Death wand on turn {hero.Turn}");
            WalkTo(hero, horn.PosX, horn.PosY);
            Collect(hero, horn);
            Assert.AreSame(hero, horn.Owner);
            Assert.IsFalse(game.IsRagnarok);
            Act(game, CreatureAction.caMove, Directions.DtZenith);
            Assert.AreSame(realm, hero.CurrentField);
            Assert.AreEqual(gate.Location, hero.Location);
            return horn;
        }

        private static void DeliverHornAndWin(NWGameSpace game)
        {
            using var route = new SeededEngine(58);
            var hero = game.Player;
            var horn = RetrieveHorn(game);

            // Bifrost kills an unprotected traveler even at full health.
            Play(game, GlobalVars.Land_GodsFortress, 43);
            WalkTo(hero, 37, 5);
            WalkTo(hero, 60, 5);
            WalkTo(hero, 66, 16);
            var wishes = PickUpWand(hero, 66, stage: false);
            Assert.IsNull(hero.FindItem("Ring_Ashes"));
            Wish(hero, wishes, "ring of ashes", spendTurn: true);
            Assert.AreEqual(3, wishes.Bonus);
            Act(game, CreatureAction.caItemRemove, hero.FindItem("Ring_Insulation").UID);
            Act(game, CreatureAction.caItemWear, hero.FindItem("Ring_Ashes").UID);
            Assert.IsFalse(hero.HasAffect(EffectID.eid_Fire));

            Play(game, GlobalVars.Land_Village, 43);
            var heimdall = game.FindCreature(GlobalVars.cid_Heimdall);
            var bridge = heimdall.CurrentField;
            int start = hero.Turn;
            while (!game.IsRagnarok) {
                Assert.Less(hero.Turn - start, 160, "Pursuing Heimdall");
                int dir = StepToNeighbor(hero, heimdall);
                if (dir == Directions.DtNone || dir == Directions.DtPlace) Act(game, CreatureAction.caWait, 0);
                else Act(game, CreatureAction.caMove, dir);
            }
            Assert.AreSame(heimdall, horn.Owner);
            Assert.AreSame(bridge, hero.CurrentField);
            Assert.AreEqual(GlobalVars.Land_Vigrid, heimdall.CurrentField.LandID);
            int delivered = hero.Turn;
            Console.WriteLine($"Heimdall took Gjall on turn {delivered}, HP {hero.HPCur}");

            game.SaveGame(15);
            game.LoadGame(15);
            hero = game.Player;
            Assert.AreEqual(delivered, hero.Turn);
            Assert.AreEqual(1090, hero.Money);
            Assert.IsTrue(hero.FindItem("Ring_Ashes").InUse);
            Assert.AreEqual(8, hero.FindItem("Wand_Death").Bonus);
            Assert.AreEqual(3, ArtifactRouteTests.WishingCharges(hero));
            CombinedDeliveryTests.CheckAllDelivered(game);
            CombinedDeliveryTests.WaitForVictory(game, "Six earned deliveries");
        }

        // Select landing rolls, requesting only lands already visited.
        private static void Play(NWGameSpace game, int land, int roll)
        {
            using var landing = new SeededEngine(roll);
            PlayToVisitedLand(game, game.Player.FindItem("GlassOcarina"), land);
        }

        private static void ReturnHomeAndReload(NWGameSpace game, int slot, int coins = 940)
        {
            var hero = game.Player;
            Play(game, GlobalVars.Land_Village, 43);
            OdinRoute.Walk(hero, hero.CurrentField.GetLayerTileCoords(33, 11), askPassage: true);
            int returned = hero.Turn;
            game.SaveGame(slot);
            game.LoadGame(slot);
            hero = game.Player;
            Assert.AreEqual(returned, hero.Turn);
            Assert.AreEqual(CreatureState.Alive, hero.State);
            Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
            Assert.IsTrue(hero.Location.Equals(33, 11));
            Assert.AreEqual(coins, hero.Money);
            Assert.AreEqual(0, hero.FindItem("Wand_Wishing").Bonus);
            Assert.AreEqual(1, CountItems(hero, "GlassOcarina"));
            foreach (var sign in new[] { "Scroll_Knowledge", "Scroll_Blessing", "Scroll_TimeStop", "Potion_Phasing", "Potion_Strength" })
                Assert.IsNull(hero.FindItem(sign), sign);
            Assert.IsFalse(game.BifrostCollapsed);
            CheckSoulDelivery(game, GlobalVars.cid_Thokk, accepted: true);
            var freyr = game.FindCreature(GlobalVars.cid_Freyr);
            Assert.IsNull(hero.FindItem("Mimming"));
            Assert.AreEqual(1, CountItems(freyr, "Mimming"));
            Assert.AreSame(freyr, freyr.FindItem("Mimming").Owner);
            Assert.AreEqual(QuestItemState.Completed, game.CheckQuestItem(GlobalVars.iid_Mimming, GlobalVars.cid_Freyr));
            Assert.IsTrue(QuestValidationTests.RequireQuest(game, GlobalVars.iid_Mimming).IsComplete);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static void PrepareForGymir(NWGameSpace game)
        {
            var hero = game.Player;
            var knowledge = CollectAt(hero, "Scroll_Knowledge", 33, 14);
            var stop = CollectAt(hero, "Scroll_TimeStop", 33, 14);
            var blessing = CollectAt(hero, "Scroll_Blessing", 35, 14);
            FieldPlay.UseScrollOn(game, blessing, EffectID.eid_Blessing, stop);
            Assert.AreEqual(ItemState.is_Blessed, stop.State);
            // Snapshot the remaining supplies before pickup removes floor entries.
            var items = hero.CurrentField.Items;
            var buffs = new List<Item>();
            var potions = new List<Item>();
            for (int i = 0; i < items.Count; i++) {
                if (items[i].Entry.Sign == "Scroll_Blessing") buffs.Add(items[i]);
                if (items[i].Entry.Sign == "Potion_Strength") potions.Add(items[i]);
            }
            foreach (var item in buffs.GetRange(0, 6)) {
                WalkTo(hero, item.PosX, item.PosY);
                Collect(hero, item);
            }
            WalkTo(hero, 37, 5);
            WalkTo(hero, 47, 5);
            CollectAt(hero, "Potion_Phasing", 44, 15);
            int start = hero.Strength;
            foreach (var potion in potions.GetRange(0, 6)) {
                WalkTo(hero, potion.PosX, potion.PosY);
                Collect(hero, potion);
                FieldPlay.UseScrollOn(game, hero.FindItem("Scroll_Blessing"), EffectID.eid_Blessing, potion);
                Assert.AreEqual(ItemState.is_Blessed, potion.State);
                Act(game, CreatureAction.caItemUse, potion.UID);
            }
            Assert.Greater(hero.Strength, start);
            Console.WriteLine($"Six blessed potions increased Strength from {start} to {hero.Strength}");
            using (new SeededEngine(28)) Act(game, CreatureAction.caItemUse, knowledge.UID);
            Assert.AreEqual(1, hero.GetAbility(AbilityID.Ab_Levitation));
        }

        private static void RecoverMimming(NWGameSpace game)
        {
            var hero = game.Player;
            var castle = game.GetField(GlobalVars.Layer_Midgard, 5, 5);
            // Save the blessed Time Stop until the approach to Jotenheim.
            OdinRoute.Walk(hero, hero.CurrentField.GetLayerTileCoords(74, 16));
            OdinRoute.Walk(hero, game.GetField(GlobalVars.Layer_Midgard, 5, 4).GetLayerTileCoords(28, 16));
            Act(game, CreatureAction.caItemUse, hero.FindItem("Scroll_TimeStop").UID);
            OdinRoute.Walk(hero, castle.GetLayerTileCoords(47, 9));
            Assert.IsTrue(game.TimeStop);
            Act(game, CreatureAction.caItemUse, hero.FindItem("Potion_Phasing").UID);
            for (int i = 0; i < 3; i++) Act(game, CreatureAction.caMove, Directions.DtSouth);
            Assert.IsTrue(hero.Location.Equals(47, 12));
            int turns = hero.Effects.FindEffectByID(EffectID.eid_Phase).Duration;
            for (int i = 0; i < turns; i++) Act(game, CreatureAction.caWait, 0);
            Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Phase));
            var gymir = game.FindCreature(GlobalVars.cid_Gymir);
            var sword = gymir.FindItem("Mimming");
            Assert.AreEqual("Mace", hero.PrimaryWeapon.Entry.Sign);
            int start = hero.Turn;
            while (gymir.State == CreatureState.Alive) {
                Assert.Less(hero.Turn - start, 90);
                Assert.IsTrue(game.TimeStop);
                Assert.AreSame(gymir, castle.FindCreature(47, 13));
                Act(game, CreatureAction.caAttackMelee, Directions.DtSouth);
            }
            Assert.AreSame(hero, gymir.LastAttacker);
            Act(game, CreatureAction.caMove, Directions.DtSouth);
            Collect(hero, sword);
            Assert.AreSame(sword, hero.FindItem("Mimming"));
            Console.WriteLine($"Collected Mimming on turn {hero.Turn} after {hero.Turn - start - 2} swings");
        }

        internal static void TravelConfused(NWGameSpace game, int roll, int layer)
        {
            var hero = game.Player;
            Assert.IsFalse(hero.Confused);
            var scroll = hero.FindItem("Scroll_Traveling");
            Assert.AreEqual(ItemState.is_Normal, scroll.State);
            Act(game, CreatureAction.caItemUse, hero.FindItem("Potion_Mead").UID);
            Assert.IsTrue(hero.Confused);
            using (new SeededEngine(roll)) Act(game, CreatureAction.caItemUse, scroll.UID);
            Assert.AreEqual(layer, hero.LayerID);
            Assert.IsNull(hero.FindItem("Scroll_Traveling"));
            Assert.IsNull(hero.FindItem("Potion_Mead"));
        }
    }
}
