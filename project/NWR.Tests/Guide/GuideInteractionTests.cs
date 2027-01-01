using System;
using System.Linq;
using BSLib;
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

namespace NWR.Tests.Guide
{
    // Controlled interactions from the Strategy Guide. Start with the village
    // fixture and supply the named items. Finding them is a separate route.
    [TestFixture]
    public class GuideInteractionTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

        private static NWGameSpace Start(bool fresh = true)
        {
            var game = HarnessBootstrap.Init(Root);
            if (fresh) SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            game.LoadGame(Slot);
            LogAssert.RequireLogMarkers(HarnessBootstrap.LogPath, "playerLoad(): ok",
                "terrainsLoad(): ok", "journalLoad(): ok");
            return game;
        }

        private static Item Supply(Player hero, string sign, ItemState state = ItemState.is_Normal)
        {
            var item = TestWorld.SpawnItem(hero, sign, 1, true);
            Assert.IsNotNull(item, sign);
            item.State = state;
            return item;
        }

        private static int Count(Player hero, string sign)
        {
            int n = 0;
            for (int i = 0; i < hero.Items.Count; ++i) {
                var item = hero.Items[i];
                if (item.Entry.Sign == sign) n += item.Count;
            }
            return n;
        }

        private static void EnchantTool(NWGameSpace game, Item tool, string result)
        {
            var hero = game.Player;
            int id = tool.UID;
            var scroll = Supply(hero, "Scroll_Enchantment");
            int scrollId = scroll.UID;
            FieldPlay.UseScrollOn(game, scroll, EffectID.eid_Enchantment, tool);
            Assert.IsNull(game.FindEntity(scrollId));
            Assert.IsNull(hero.FindItem("Scroll_Enchantment"));
            Assert.AreSame(tool, game.FindEntity(id));
            Assert.AreSame(tool, hero.FindItem(result));
            Assert.IsTrue(tool.Identified, result + (tool.InUse ? " wielded" : " packed"));
        }

        private static void CheckNet(Player hero, bool wielded)
        {
            Assert.AreEqual(1, Count(hero, "Net"));
            var net = hero.FindItem("Net");
            Assert.AreSame(hero, net.Owner);
            Assert.AreSame(net, hero.Space.FindEntity(net.UID));
            Assert.IsTrue(net.Identified);
            Assert.AreEqual(4f, net.Weight);
            Assert.AreEqual(0, net.Bonus);
            Assert.AreEqual(wielded, net.InUse);
            Assert.AreSame(wielded ? net : null, hero.PrimaryWeapon);
            Assert.AreEqual(wielded, hero.Body.GetOccupiedPart(net) != null);
        }

        private static void CheckEnchantedTools(Player hero, bool wielded, float weight)
        {
            CheckNet(hero, wielded);
            Assert.AreEqual(weight, hero.TotalWeight, 0.001f);
            Assert.IsNull(hero.FindItem("Scroll_Enchantment"));
            Assert.IsNull(hero.FindItem("Anvil"));
            Assert.AreEqual(1, Count(hero, "PlatinumAnvil"));
            var anvil = hero.FindItem("PlatinumAnvil");
            Assert.AreSame(hero, anvil.Owner);
            Assert.AreSame(anvil, hero.Space.FindEntity(anvil.UID));
            Assert.IsTrue(anvil.Identified);
            Assert.AreEqual(200f, anvil.Weight);
            Assert.IsFalse(anvil.InUse);
            Assert.IsNull(hero.Body.GetOccupiedPart(anvil));
            Assert.AreEqual(BaseLocale.GetStr(RS.rs_NoAnvil), hero.Craft.CheckSmithyTools());
        }

        // ITEM-05. None of the four transformation inputs can be wielded.
        // Compare an unidentified net in both positions, with a packed anvil as a positive control.
        [Test]
        public void Enchantment_IdentifiesPackedAndWieldedNetsButTransformsSmithyAnvil()
        {
            foreach (bool wielded in new[] { false, true }) {
                using (new SeededEngine(69)) CheckToolEnchantment(wielded);
            }
        }

        private static void CheckToolEnchantment(bool wielded)
        {
            int turn;
            float weight;
            using (var game = Start()) {
                var hero = game.Player;
                var net = TestWorld.SpawnItem(hero, "Net", 1, false);
                Assert.IsNotNull(net);
                Assert.AreEqual(4f, net.Weight);
                Assert.AreEqual(0, net.Bonus);
                var anvil = Supply(hero, "Anvil");
                Supply(hero, "Tongs");
                Supply(hero, "Wand_Fire");
                Assert.IsEmpty(hero.Craft.CheckSmithyTools());
                Assert.AreEqual(130f, anvil.Weight);
                weight = hero.TotalWeight;

                Quests.QuestAcquisitionTests.Act(game, CreatureAction.caItemRemove, hero.PrimaryWeapon.UID);
                Assert.IsTrue(hero.CanBeUsed(net));
                Assert.IsFalse(hero.CanBeUsed(anvil));
                Quests.QuestAcquisitionTests.Act(game, CreatureAction.caItemWear, anvil.UID);
                Assert.IsFalse(anvil.InUse);
                Assert.IsNull(hero.PrimaryWeapon);
                if (wielded) Quests.QuestAcquisitionTests.Act(game, CreatureAction.caItemWear, net.UID);
                Assert.AreEqual(wielded, net.InUse);
                Assert.IsFalse(net.Identified);
                EnchantTool(game, net, "Net");
                CheckNet(hero, wielded);
                Assert.AreEqual(weight, hero.TotalWeight, 0.001f);
                Assert.IsEmpty(hero.Craft.CheckSmithyTools());

                EnchantTool(game, anvil, "PlatinumAnvil");
                CheckEnchantedTools(hero, wielded, weight + 70f);
                turn = hero.Turn;
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = Start(false)) {
                var hero = game.Player;
                Assert.AreEqual(turn, hero.Turn);
                CheckEnchantedTools(hero, wielded, weight + 70f);
                if (wielded) {
                    Quests.QuestAcquisitionTests.Act(game, CreatureAction.caItemRemove, hero.PrimaryWeapon.UID);
                }
                CheckNet(hero, false);
                Assert.IsTrue(hero.CanBeUsed(hero.FindItem("Mace")));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        private static void TakeFoodTestTurn(NWGameSpace game, CreatureAction action, Item item, int nutrition = 0)
        {
            var hero = game.Player;
            int turn = hero.Turn;
            int satiety = hero.Satiety;
            game.DoPlayerAction(action, item.UID);
            game.ProcessGameStep();
            Assert.AreEqual(CreatureState.Alive, hero.State, action.ToString());
            Assert.AreEqual(turn + 1, hero.Turn, action.ToString());
            Assert.AreEqual(satiety + nutrition - 1, hero.Satiety, action.ToString());
        }

        // ITEM-14. Strength 8 isolates HP clamping and capacity restoration from natural healing.
        [Test]
        public void FamineAndDraining_CompareWornTurnsWithAshesAcrossReload()
        {
            foreach (var sign in new[] { "Ring_Ashes", "Ring_Famine", "Ring_Draining" }) {
                using (new SeededEngine(69))
                using (var game = Start()) {
                    var hero = game.Player;
                    PrepareRelocationField(hero);
                    hero.Strength = 8;
                    hero.Satiety = 1000;
                    hero.HPCur = hero.HPMax = 30;
                    Supply(hero, sign);
                    int start = hero.Turn;
                    for (int step = 1; step <= 25; step++) {
                        var ring = hero.FindItem(sign);
                        bool worn = step >= 3 && step < 24;
                        var messages = ((TestHost)GlobalVars.nwrHost).Messages;
                        messages.Clear();
                        if (step == 3 || step == 24) VillageShop.Equip(game, ring, worn);
                        else TestWorld.RunTurns(game, 1);

                        // Two unworn turns, 21 worn ticks, then removal and one more turn.
                        int ticks = Math.Min(21, Math.Max(0, step - 2));
                        int loss = sign == "Ring_Draining" ? (ticks + 4) / 5 : 0;
                        int max = worn ? 30 - loss : 30;
                        int penalty = sign == "Ring_Famine" ? 10 * ticks : 0;
                        Assert.AreEqual(30 - loss, hero.HPCur, sign + " HP step " + step);
                        Assert.AreEqual(max, hero.HPMax_Renamed, sign + " capacity step " + step);
                        Assert.AreEqual(sign == "Ring_Draining" && step == 3,
                            messages.Contains(BaseLocale.GetStr(RS.rs_DrainingWarning)), sign + " warning step " + step);
                        Assert.AreEqual(1000 - step - penalty, hero.Satiety, sign);
                        Assert.AreEqual(start + step, hero.Turn);
                        Assert.AreEqual(worn, ring.InUse, sign);
                        if (step != 5 && step != 23 && step != 24) continue;

                        int savedHP = hero.HPCur, savedFood = hero.Satiety;
                        game.SaveGame(Slot);
                        game.LoadGame(Slot);
                        hero = game.Player;
                        Assert.AreEqual(1, Count(hero, sign));
                        ring = hero.FindItem(sign);
                        Assert.AreSame(hero, ring.Owner);
                        Assert.AreEqual(worn, ring.InUse);
                        Assert.AreEqual(8, hero.Strength);
                        Assert.AreEqual(start + step, hero.Turn);
                        Assert.AreEqual(savedFood, hero.Satiety);
                        Assert.AreEqual(savedHP, hero.HPCur);
                        Assert.AreEqual(max, hero.HPMax_Renamed);
                    }
                    Console.WriteLine("{0} after 25 turns: satiety {1}, HP {2}/{3}",
                        sign, hero.Satiety, hero.HPCur, hero.HPMax_Renamed);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        // FOOD-04. The ring and the meal can both trigger on a wait.
        // Count sources independently, without assuming an exact jump rate.
        [Test]
        public void Relocation_RemovingRingAfterReloadLeavesOnlyTheMeal()
        {
            foreach (string sign in new[] { null, "Knilb", "Nymph" }) {
                using (new SeededEngine(39)) CheckRelocation(sign);
            }
        }

        private static void PrepareRelocationField(Player hero)
        {
            var field = hero.Space.GetField(GlobalVars.Layer_Svartalfheim3, 1, 2);
            field.FillBackground(PlaceID.pid_Floor);
            field.FillForeground(PlaceID.pid_Undefined);
            field.Creatures.Clear();
            hero.TransferTo(GlobalVars.Layer_Svartalfheim3, 1, 2, 10, 10, StaticData.MapArea, true, false);
        }

        private static void CheckRelocation(string sign)
        {
            bool fed = sign != null;
            using (var game = Start()) {
                var hero = game.Player;
                PrepareRelocationField(hero);
                hero.Satiety = 1000;
                var ring = Supply(hero, "Ring_Relocation");
                if (fed) {
                    var meal = SupplyMeal(game, sign);
                    Assert.AreEqual(sign == "Knilb" ? 6 : 7, meal.Satiety);
                    TakeFoodTestTurn(game, CreatureAction.caItemUse, meal, meal.Satiety);
                    Assert.IsNull(hero.FindItem("DeadBody"));
                }
                CheckRelocationSources(hero, fed, false);
                TakeFoodTestTurn(game, CreatureAction.caItemWear, ring);
                CheckRelocationSources(hero, fed, true);
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = Start(false)) {
                var hero = game.Player;
                CheckRelocationSources(hero, fed, true);
                WaitForJumps(game, true);
                TakeFoodTestTurn(game, CreatureAction.caItemRemove, hero.FindItem("Ring_Relocation"));
                CheckRelocationSources(hero, fed, false);
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = Start(false)) {
                var hero = game.Player;
                CheckRelocationSources(hero, fed, false);
                if (fed) {
                    int vials = Count(hero, "Vial");
                    TakeFoodTestTurn(game, CreatureAction.caItemUse, hero.FindItem("Potion_Curing"));
                    Assert.AreEqual(vials + 1, Count(hero, "Vial"));
                    CheckRelocationSources(hero, true, false);
                    hero.SetAbility(AbilityID.Resist_Teleport, 100);
                    WaitForJumps(game, false);
                    hero.SetAbility(AbilityID.Resist_Teleport, 0);
                }
                WaitForJumps(game, fed);
                if (fed) CheckLocusChoice(game, sign == "Nymph");
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        private static void CheckRelocationSources(Player hero, bool fed, bool worn)
        {
            var ring = hero.FindItem("Ring_Relocation");
            Assert.AreEqual(1, Count(hero, "Ring_Relocation"));
            Assert.AreSame(hero, ring.Owner);
            Assert.AreEqual(worn, ring.InUse);
            int meals = 0, rings = 0;
            for (int i = 0; i < hero.Effects.Count; i++) {
                var effect = hero.Effects[i];
                if (effect.CLSID != (int)EffectID.eid_Relocation) continue;
                Assert.AreEqual(EffectAction.ea_RandomTurn, effect.Action);
                Assert.AreEqual(0, effect.Duration);
                if (effect.Source == null) meals++;
                else {
                    Assert.AreSame(ring, effect.Source);
                    rings++;
                }
            }
            Assert.AreEqual(fed ? 1 : 0, meals);
            Assert.AreEqual(worn ? 1 : 0, rings);
        }

        private static void WaitForJumps(NWGameSpace game, bool expectMovement)
        {
            var hero = game.Player;
            int turn = hero.Turn, satiety = hero.Satiety, jumps = 0;
            var field = hero.CurrentField;
            using (new SeededEngine(39)) {
                for (int i = 0; i < 40; i++) {
                    var from = hero.Location;
                    TestWorld.RunTurns(game, 1);
                    Assert.AreSame(field, hero.CurrentField);
                    Assert.AreSame(hero, field.FindCreature(hero.PosX, hero.PosY));
                    if (from.Equals(hero.Location)) continue;
                    Assert.IsNull(field.FindCreature(from.X, from.Y));
                    jumps++;
                }
            }
            Console.WriteLine("Relocation moves in 40 waits: {0}", jumps);
            Assert.AreEqual(expectMovement, jumps > 0);
            Assert.AreEqual(turn + 40, hero.Turn);
            Assert.AreEqual(satiety - 40, hero.Satiety);
        }

        // FOOD-07. Walk into a real phase trap and let equipment ticks choose
        // the destination. Remove the ring before testing ordinary movement.
        [Test]
        public void Relocation_LeavesPhaseTrapBehindWhileDelusionStaysCaught()
        {
            foreach (string sign in new[] { "Ring_Delusion", "Ring_Relocation" }) {
                using (new SeededEngine(39)) {
                    bool escape = sign == "Ring_Relocation";
                    var origin = new ExtPoint(11, 10);
                    ExtPoint landing;
                    int turn;
                    using (var game = Start()) {
                        var hero = game.Player;
                        PrepareRelocationField(hero);
                        var field = hero.CurrentField;
                        field.GetTile(11, 10).Foreground = PlaceID.pid_PhaseTrap;
                        QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtEast);
                        Assert.AreEqual(origin, hero.Location);
                        var trap = hero.Effects.FindEffectByID(EffectID.eid_PhaseTrap);
                        Assert.IsNotNull(trap);
                        int duration = trap.Duration, before = hero.Turn;
                        var ring = Supply(hero, sign);
                        TakeFoodTestTurn(game, CreatureAction.caItemWear, ring);
                        Assert.IsTrue(ring.InUse);
                        for (int i = 0; i < 40 && hero.Location.Equals(origin); i++)
                            TestWorld.RunTurns(game, 1);
                        landing = hero.Location;
                        Assert.AreEqual(escape, !origin.Equals(landing));
                        Assert.AreEqual(escape ? 9 : 41, hero.Turn - before);
                        TakeFoodTestTurn(game, CreatureAction.caItemRemove, ring);
                        Assert.IsFalse(ring.InUse);
                        Assert.AreEqual(landing, hero.Location);
                        Assert.AreSame(hero, field.FindCreature(landing.X, landing.Y));
                        if (escape) Assert.IsNull(field.FindCreature(11, 10));
                        else Assert.AreEqual(duration - (hero.Turn - before), trap.Duration);
                        turn = hero.Turn;
                        game.SaveGame(Slot);
                        CheckStepAfterRing(game, landing, escape);
                    }
                    using (var game = Start(false)) {
                        Assert.AreEqual(turn, game.Player.Turn);
                        Assert.IsFalse(game.Player.FindItem(sign).InUse);
                        CheckStepAfterRing(game, landing, escape);
                    }
                }
            }
        }

        private static void CheckStepAfterRing(NWGameSpace game, ExtPoint landing, bool escape)
        {
            var hero = game.Player;
            var field = hero.CurrentField;
            Assert.AreEqual(landing, hero.Location);
            Assert.AreEqual(PlaceID.pid_PhaseTrap, field.GetTile(11, 10).ForeBase);
            Assert.IsTrue(hero.CanMove(field, landing.X - 1, landing.Y));
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtWest);
            Assert.AreEqual(escape ? landing.X - 1 : landing.X, hero.PosX);
            Assert.AreEqual(landing.Y, hero.PosY);
            Assert.AreSame(hero, field.FindCreature(hero.PosX, hero.PosY));
            Assert.AreEqual(escape, hero.Effects.FindEffectByID(EffectID.eid_PhaseTrap) == null);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void LocusMastery_OnlyASuccessfulRingJumpReleasesTheOriginalTrap()
        {
            using (new SeededEngine(39))
            using (var game = Start()) {
                var hero = game.Player;
                PrepareRelocationField(hero);
                var field = hero.CurrentField;
                var host = (TestHost)GlobalVars.nwrHost;
                field.GetTile(11, 10).Foreground = PlaceID.pid_PhaseTrap;
                QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtEast);
                var trap = hero.Effects.FindEffectByID(EffectID.eid_PhaseTrap);
                Assert.IsNotNull(trap);
                TakeFoodTestTurn(game, CreatureAction.caItemWear, Supply(hero, "Ring_LocusMastery"));
                TakeFoodTestTurn(game, CreatureAction.caItemWear, Supply(hero, "Ring_Relocation"));
                var origin = hero.Location;
                var destination = new ExtPoint(12, 10);
                AwaitLanding(game, host);
                int remaining = trap.Duration;
                host.AnswerPlace(origin);
                Assert.AreEqual(origin, hero.Location);
                Assert.AreSame(trap, hero.Effects.FindEffectByID(EffectID.eid_PhaseTrap));
                Assert.AreEqual(remaining, trap.Duration);

                AwaitLanding(game, host);
                field.FillBackground(PlaceID.pid_Rock);
                field.GetTile(11, 10).Background = PlaceID.pid_Floor;
                host.AnswerPlace(destination);
                Assert.AreEqual(origin, hero.Location);
                Assert.AreSame(trap, hero.Effects.FindEffectByID(EffectID.eid_PhaseTrap));

                field.FillBackground(PlaceID.pid_Floor);
                field.GetTile(12, 10).Foreground = PlaceID.pid_PhaseTrap;
                AwaitLanding(game, host);
                host.AnswerPlace(destination);
                Assert.AreEqual(destination, hero.Location);
                var next = hero.Effects.FindEffectByID(EffectID.eid_PhaseTrap);
                Assert.IsNotNull(next);
                Assert.AreNotSame(trap, next, "Landing in another hole must trigger a fresh trap");
                AwaitLanding(game, host);
                host.AnswerPlace(new ExtPoint(13, 10));
                Assert.AreEqual(13, hero.PosX);
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_PhaseTrap));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        private static void CheckLocusChoice(NWGameSpace game, bool corner)
        {
            var hero = game.Player;
            var host = (TestHost)GlobalVars.nwrHost;
            var ring = Supply(hero, "Ring_LocusMastery");
            TakeFoodTestTurn(game, CreatureAction.caItemWear, ring);
            var from = hero.Location;
            AwaitLanding(game, host);
            Assert.AreEqual(from, hero.Location);
            var landing = corner ? new ExtPoint(0, 0) : new ExtPoint(from.X == 10 ? 11 : 10, 10);
            int turn = hero.Turn;
            host.AnswerPlace(landing);
            Assert.AreEqual(landing, hero.Location);
            Assert.AreSame(hero, hero.CurrentField.FindCreature(landing.X, landing.Y));
            Assert.AreEqual(turn, hero.Turn);

            AwaitLanding(game, host);
            host.AnswerPlace(landing);
            Assert.AreEqual(landing, hero.Location, "Choosing the current tile must not trigger a random jump");
            Assert.AreSame(hero, hero.CurrentField.FindCreature(landing.X, landing.Y));
        }

        private static void AwaitLanding(NWGameSpace game, TestHost host)
        {
            for (int i = 0; i < 40 && host.PendingTarget == null; i++) TestWorld.RunTurns(game, 1);
            Assert.IsNotNull(host.PendingTarget);
            Assert.AreEqual(EffectID.eid_Relocation, host.PendingTarget.EffID);
        }

        // FOOD-05. Change the requested tile while a real Locus Mastery
        // prompt is open. A failed landing must not clear either occupant.
        [Test]
        public void LocusMastery_RetriesBlockedLandingsWithoutDisplacingActors()
        {
            foreach (string target in new[] { "occupied", "rock", "sealed" }) {
                using (new SeededEngine(39)) CheckBlockedLanding(target);
            }
        }

        private static void CheckBlockedLanding(string target)
        {
            var origin = new ExtPoint(10, 10);
            var requested = new ExtPoint(11, 10);
            ExtPoint final;
            using (var game = Start()) {
                var hero = game.Player;
                PrepareRelocationField(hero);
                var field = hero.CurrentField;
                var host = (TestHost)GlobalVars.nwrHost;
                TakeFoodTestTurn(game, CreatureAction.caItemWear, Supply(hero, "Ring_LocusMastery"));
                TakeFoodTestTurn(game, CreatureAction.caItemWear, Supply(hero, "Ring_Relocation"));
                AwaitLanding(game, host);
                Assert.AreEqual(origin, hero.Location);
                int turn = hero.Turn;
                if (target == "sealed") {
                    field.FillBackground(PlaceID.pid_Rock);
                    field.GetTile(10, 10).Background = PlaceID.pid_Floor;
                    field.GetTile(11, 10).Background = PlaceID.pid_Floor;
                }
                if (target == "rock") {
                    field.GetTile(11, 10).Background = PlaceID.pid_Rock;
                } else {
                    var rat = field.AddCreature(11, 10, game.FindDataEntry("Rat").GUID);
                    Assert.AreSame(rat, field.FindCreature(11, 10));
                }

                host.AnswerPlace(requested);
                final = hero.Location;
                Assert.AreEqual(turn, hero.Turn);
                Assert.AreNotEqual(requested, final, target);
                Assert.AreEqual(target == "sealed", final.Equals(origin), target);
                Assert.AreSame(hero, field.FindCreature(final.X, final.Y));
                Assert.IsTrue(hero.CanMove(field, final.X, final.Y));
                if (target != "sealed") Assert.IsNull(field.FindCreature(origin.X, origin.Y));
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = Start(false)) {
                var field = game.Player.CurrentField;
                Assert.AreEqual(final, game.Player.Location);
                Assert.AreSame(game.Player, field.FindCreature(final.X, final.Y));
                if (target == "rock") Assert.IsNull(field.FindCreature(11, 10));
                else Assert.AreEqual(game.FindDataEntry("Rat").GUID, field.FindCreature(11, 10).CLSID);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void CockatriceHandling_CompareBareHandsGauntletsAndResistanceWithRat()
        {
            using var seed = new SeededEngine(58);
            foreach (var sign in new[] { "Cockatrice", "Rat" }) {
                foreach (var protection in new[] { "none", "gloves", "resistance" }) {
                    using var game = Start();
                    var hero = game.Player;
                    if (protection == "gloves") {
                        var gloves = Supply(hero, "Gauntlets");
                        TakeFoodTestTurn(game, CreatureAction.caItemWear, gloves);
                        Assert.IsTrue(gloves.InUse);
                    }
                    hero.SetAbility(AbilityID.Resist_Petrification, protection == "resistance" ? 100 : 0);
                    var body = SupplyMeal(game, sign);
                    TakeFoodTestTurn(game, CreatureAction.caItemDrop, body);
                    Assert.IsNull(hero.FindItem("DeadBody"));
                    TakeFoodTestTurn(game, CreatureAction.caItemPickup, body);
                    Assert.AreSame(body, hero.FindItem("DeadBody"));
                    Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Stoning));
                    Assert.AreEqual(BodypartType.bp_None, body.EquipmentKind);
                    Assert.IsFalse(hero.CanBeUsed(body));
                    game.SaveGame(Slot);
                    game.LoadGame(Slot);
                    var saved = game.Player.FindItem("DeadBody");
                    Assert.AreEqual(sign, ((NWCreature)saved.Contents[0]).Entry.Sign);
                    Assert.IsFalse(game.Player.CanBeUsed(saved));
                    Assert.IsNull(game.Player.Effects.FindEffectByID(EffectID.eid_Stoning));
                }
            }
        }

        // FOOD-03. The two meals kill on contact, without the gaze's persistent effect.
        [Test]
        public void PetrifyingMeals_CompareResistanceSecondLifeAndGazeAfterReload()
        {
            using (new SeededEngine(58)) {
                foreach (string sign in new[] { "Basilisk", "Cockatrice" }) {
                    foreach (int resistance in new[] { 0, 1 }) {
                        CheckPetrifyingMeal(sign, resistance, false);
                    }
                    CheckPetrifyingMeal(sign, 0, true);
                }
                CheckGazeRescue();
            }
        }

        private static void CheckPetrifyingMeal(string sign, int resistance, bool secondLife)
        {
            using (var game = Start()) {
                var hero = game.Player;
                if (secondLife) TakeFoodTestTurn(game, CreatureAction.caItemUse, Supply(hero, "Potion_SecondLife"));
                Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Petrification));
                hero.Satiety = 1000;
                if (resistance > 0) {
                    int before = hero.Constitution;
                    var dragon = SupplyMeal(game, "HelDragon");
                    TakeFoodTestTurn(game, CreatureAction.caItemUse, dragon, 87);
                    Assert.IsNull(hero.FindItem("DeadBody"));
                    Assert.That(hero.Constitution - before, Is.InRange(1, 5));
                    Assert.AreEqual(1, hero.GetAbility(AbilityID.Resist_Petrification));
                }
                SupplyMeal(game, sign);
                Supply(hero, "ClayLump");
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            int turn, satiety;
            using (var game = Start(false)) {
                var hero = game.Player;
                var meal = hero.FindItem("DeadBody");
                Assert.AreEqual(sign, ((NWCreature)meal.Contents[0]).Entry.Sign);
                Assert.AreEqual(resistance, hero.GetAbility(AbilityID.Resist_Petrification));
                Assert.AreEqual(secondLife, hero.Effects.FindEffectByID(EffectID.eid_Immortal) != null);
                turn = hero.Turn;
                Assert.AreEqual(sign == "Basilisk" ? 41 : 1, meal.Satiety);
                satiety = hero.Satiety + meal.Satiety;
                game.DoPlayerAction(CreatureAction.caItemUse, meal.UID);
                Assert.AreEqual(satiety, hero.Satiety);
                Assert.IsNull(hero.FindItem("DeadBody"));
                Assert.IsFalse(hero.Stoning);
                Console.WriteLine("{0} resistance {1} Second Life {2} state {3} satiety {4} floor {5}",
                    sign, resistance, secondLife, hero.State, hero.Satiety, hero.CurrentField.Items.IndexOf(meal));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                if (resistance == 0) {
                    Assert.AreEqual(CreatureState.Dead, hero.State);
                    Assert.AreEqual(-1, hero.CurrentField.Items.IndexOf(meal));
                    return;
                }
                Assert.AreEqual(-1, hero.CurrentField.Items.IndexOf(meal));
                game.ProcessGameStep();
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = Start(false)) {
                var hero = game.Player;
                Assert.AreEqual(CreatureState.Alive, hero.State);
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.AreEqual(satiety - 1, hero.Satiety);
                Assert.IsFalse(hero.Stoning);
                Assert.AreEqual(resistance, hero.GetAbility(AbilityID.Resist_Petrification));
                Assert.IsNull(hero.FindItem("DeadBody"));
                Assert.IsNotNull(hero.FindItem("ClayLump"));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        private static void CheckGazeRescue()
        {
            using (var game = Start()) {
                var hero = game.Player;
                Supply(hero, "ClayLump");
                var bird = new NWCreature(game, null);
                bird.InitEx(game.FindDataEntry("Cockatrice").GUID, true, false);
                hero.SetAbility(AbilityID.Resist_Petrification, 100);
                bird.AttackSpecialEffect(hero);
                Assert.IsFalse(hero.Stoning);
                hero.SetAbility(AbilityID.Resist_Petrification, 0);
                bird.AttackSpecialEffect(hero);
                Assert.IsTrue(hero.Stoning);
                Assert.AreEqual(0, hero.Effects.FindEffectByID(EffectID.eid_Stoning).Duration);
                Assert.IsFalse(hero.HasTurn());
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = Start(false)) {
                var hero = game.Player;
                Assert.IsTrue(hero.Stoning);
                int turn = hero.Turn;
                TestWorld.RunTurns(game, 12);
                Assert.AreEqual(turn + 12, hero.Turn);
                Assert.AreEqual(0, hero.Effects.FindEffectByID(EffectID.eid_Stoning).Duration);
                Assert.IsFalse(hero.HasTurn());
                var clay = hero.FindItem("ClayLump");
                TakeFoodTestTurn(game, CreatureAction.caItemUse, clay, clay.Satiety);
                Assert.IsFalse(hero.Stoning);
                Assert.IsNull(hero.FindItem("ClayLump"));
                Assert.IsTrue(hero.HasTurn());
                Assert.AreEqual(CreatureState.Alive, hero.State);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        // CURE-09. Characterize the commands accepted during persistent gaze
        // stoning. HasTurn is also used by AI and is not a manual input gate.
        [Test]
        public void CockatriceGaze_SelfPolymorphLeavesStoningUntilClayAfterReload()
        {
            using (new SeededEngine(390)) {
                using (var game = Start()) {
                    var hero = game.Player;
                    Supply(hero, "Wand_Polymorph").Bonus = 3;
                    Supply(hero, "ClayLump");
                    var bird = new NWCreature(game, null);
                    bird.InitEx(game.FindDataEntry("Cockatrice").GUID, true, false);
                    hero.SetAbility(AbilityID.Resist_Petrification, 0);
                    bird.AttackSpecialEffect(hero);
                    Assert.IsTrue(hero.Stoning);
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = Start(false)) {
                    var hero = game.Player;
                    Assert.IsFalse(hero.HasTurn());
                    var wand = hero.FindItem("Wand_Polymorph");
                    game.DoPlayerAction(CreatureAction.caItemUse, wand.UID);
                    ((TestHost)GlobalVars.nwrHost).AnswerDirection(Directions.DtPlace);
                    game.ProcessGameStep();
                    Assert.AreEqual(1, hero.Turn);
                    Assert.AreEqual(2, wand.Bonus);
                    Assert.AreEqual("Viking", hero.Entry.Sign);
                    Assert.IsTrue(hero.Stoning);
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = Start(false)) {
                    var hero = game.Player;
                    Assert.IsTrue(hero.Stoning);
                    Assert.IsFalse(hero.HasTurn());
                    int y = hero.PosY;
                    game.DoPlayerAction(CreatureAction.caMove, Directions.DtSouth);
                    game.ProcessGameStep();
                    Assert.AreEqual(y + 1, hero.PosY);
                    Assert.AreEqual(2, hero.Turn);
                    Assert.IsTrue(hero.Stoning);
                    Assert.IsFalse(hero.HasTurn());
                    var clay = hero.FindItem("ClayLump");
                    TakeFoodTestTurn(game, CreatureAction.caItemUse, clay, clay.Satiety);
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = Start(false)) {
                    var hero = game.Player;
                    Assert.AreEqual(3, hero.Turn);
                    Assert.AreEqual(2, hero.FindItem("Wand_Polymorph").Bonus);
                    Assert.IsNull(hero.FindItem("ClayLump"));
                    Assert.IsFalse(hero.Stoning);
                    Assert.IsTrue(hero.HasTurn());
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        private static Item SupplyMeal(NWGameSpace game, string sign)
        {
            var meal = Supply(game.Player, "DeadBody");
            var corpse = new NWCreature(game, null);
            corpse.InitEx(game.FindDataEntry(sign).GUID, true, false);
            corpse.State = CreatureState.Dead;
            corpse.Turn = -10;
            meal.Contents.Add(corpse);
            return meal;
        }

        private static void EatFireDragon(NWGameSpace game)
        {
            var hero = game.Player;
            var meal = SupplyMeal(game, "FireDragon");
            Assert.AreEqual(85, meal.Satiety);

            int mealId = meal.UID;
            TakeFoodTestTurn(game, CreatureAction.caItemUse, meal, meal.Satiety);
            Assert.IsNull(game.FindEntity(mealId));
            Assert.IsNull(hero.FindItem("DeadBody"));
        }

        private static int SaveProtectedViking()
        {
            using (var game = Start()) {
                var hero = game.Player;
                Assert.AreEqual(GlobalVars.cid_Viking, hero.CLSID);
                Assert.AreEqual(0, Count(hero, "Vial"));
                foreach (string sign in new[] { "Potion_Invulnerability", "Potion_SecondLife" }) {
                    var potion = Supply(hero, sign);
                    Quests.QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, potion.UID);
                    Assert.IsNull(hero.FindItem(sign));
                }
                Assert.AreEqual(2, Count(hero, "Vial"));
                Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Immortal));
                int duration = hero.Effects.FindEffectByID(EffectID.eid_Invulnerable).Duration;
                Assert.Greater(duration, 0);
                hero.HPCur = 1;
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                return duration;
            }
        }

        // A Viking died after repeated crush messages on the return from
        // Mimer's Well. Isolate the skill from AI, melee rolls and healing.
        [Test]
        public void HillGiantCrush_PreservesSecondLifeUntilInvulnerabilityExpiresAfterReload()
        {
            using (new SeededEngine(69)) {
                int duration = SaveProtectedViking();

                using (var game = Start(false))
                using (var giant = new NWCreature(game, null))
                using (var target = new EffectExt()) {
                    var hero = game.Player;
                    giant.InitEx(game.FindDataEntry("HillGiant").GUID, true, false);
                    Assert.Greater(giant.GetSkill(SkillID.Sk_Hillgiant_Crush), 0);
                    target.SetParam(EffectParams.ep_Creature, hero);
                    Assert.AreEqual(1, hero.HPCur);
                    Assert.AreEqual(2, Count(hero, "Vial"));
                    Assert.AreEqual(duration, hero.Effects.FindEffectByID(EffectID.eid_Invulnerable).Duration);
                    var secondLife = hero.Effects.FindEffectByID(EffectID.eid_Immortal);
                    Assert.IsNotNull(secondLife);
                    var messages = ((TestHost)GlobalVars.nwrHost).Messages;
                    messages.Clear();

                    giant.UseSkill(SkillID.Sk_Hillgiant_Crush, target);
                    Assert.AreEqual(CreatureState.Alive, hero.State);
                    Assert.AreEqual(1, hero.HPCur);
                    Assert.AreEqual(duration, hero.Effects.FindEffectByID(EffectID.eid_Invulnerable).Duration);
                    Assert.AreSame(secondLife, hero.Effects.FindEffectByID(EffectID.eid_Immortal));
                    CollectionAssert.Contains(messages, BaseLocale.GetStr(RS.rs_YouAreBeingCrushed));
                    CollectionAssert.DoesNotContain(messages, BaseLocale.GetStr(RS.rs_SecondLife));

                    // Tick effects alone so the same Viking still has 1 HP when protection expires.
                    for (int tick = 0; tick < duration; tick++) hero.Effects.Execute();
                    Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Invulnerable));
                    Assert.AreSame(secondLife, hero.Effects.FindEffectByID(EffectID.eid_Immortal));
                    giant.UseSkill(SkillID.Sk_Hillgiant_Crush, target);
                    Assert.AreEqual(CreatureState.Alive, hero.State);
                    Assert.AreEqual(1, hero.HPCur);
                    Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Immortal));
                    CollectionAssert.Contains(messages, BaseLocale.GetStr(RS.rs_SecondLife));
                    giant.UseSkill(SkillID.Sk_Hillgiant_Crush, target);
                    Assert.AreEqual(CreatureState.Dead, hero.State);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void HillGiantAI_CrushesAdjacentVikingAndApproachesFromTwoTiles()
        {
            int duration;
            using (new SeededEngine(69)) duration = SaveProtectedViking();
            CheckHillGiantTurn(1, duration, removeProtection: true);
            CheckHillGiantTurn(1, duration);
            CheckHillGiantTurn(2, duration);
        }

        private static void CheckHillGiantTurn(int distance, int duration, bool removeProtection = false)
        {
            const int heroX = 5;
            const int y = 8;
            bool adjacent = distance == 1;
            bool spendsLife = adjacent && removeProtection;
            string attempt = "Hill Giant at distance " + distance + (removeProtection ? " (unprotected)" : " (protected)");
            using (new SeededEngine(69))
            using (var game = Start(false)) {
                var hero = game.Player;
                var field = game.GetField(GlobalVars.Layer_Midgard, 1, 1);
                // Use the same straight corridor in each reload so a step is unambiguous.
                for (int x = heroX - 1; x <= heroX + 3; x++) {
                    for (int row = y - 1; row <= y + 1; row++) {
                        Assert.IsNull(field.FindCreature(x, row), attempt);
                        Assert.IsNull(field.FindItem(x, row), attempt);
                        var tile = field.GetTile(x, row);
                        tile.Background = PlaceID.pid_Floor;
                        tile.Foreground = (ushort)(row == y ? PlaceID.pid_Undefined : PlaceID.pid_WallN);
                    }
                }
                hero.TransferTo(GlobalVars.Layer_Midgard, 1, 1, heroX, y, StaticData.MapArea, true, false);
                var giant = game.AddCreatureEx(hero.LayerID, 1, 1, heroX + distance, y,
                    game.FindDataEntry("HillGiant").GUID);
                Assert.IsNotNull(giant, attempt);
                Assert.AreSame(hero, giant.FindEnemy(), attempt);
                Assert.AreEqual(new ExtPoint(heroX, y), hero.Location, attempt);
                Assert.AreEqual(new ExtPoint(heroX + distance, y), giant.Location, attempt);
                Assert.AreEqual(1, hero.HPCur, attempt);
                hero.HPMax = 1; // Prevent turn recovery from masking a lethal 1-HP hit.

                var protection = hero.Effects.FindEffectByID(EffectID.eid_Invulnerable);
                var secondLife = hero.Effects.FindEffectByID(EffectID.eid_Immortal);
                Assert.IsNotNull(protection, attempt);
                Assert.AreEqual(duration, protection.Duration, attempt);
                if (removeProtection) {
                    hero.DoneEffect(EffectID.eid_Invulnerable, null);
                    Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Invulnerable), attempt);
                }
                Assert.IsNotNull(secondLife, attempt);
                Assert.IsNull(hero.LastAttacker, attempt);
                int heroTurn = hero.Turn;
                int giantTurn = giant.Turn;
                var messages = ((TestHost)GlobalVars.nwrHost).Messages;
                messages.Clear();
                TestWorld.RunTurns(game, 1);

                string crushText = BaseLocale.GetStr(RS.rs_YouAreBeingCrushed);
                string secondLifeText = BaseLocale.GetStr(RS.rs_SecondLife);
                int crushes = messages.Count(message => message == crushText);
                int secondLifeUses = messages.Count(message => message == secondLifeText);
                var remaining = hero.Effects.FindEffectByID(EffectID.eid_Invulnerable);
                Console.WriteLine("{0}: Crush {1}, melee {2}, HP {3}, Second Life uses {4}, " +
                    "Invulnerability {5}->{6}, giant ({7},{8}), player turn +{9}, giant ticks +{10}",
                    attempt, crushes, hero.LastAttacker == giant, hero.HPCur, secondLifeUses, removeProtection ? 0 : duration,
                    remaining?.Duration ?? 0, giant.PosX, giant.PosY, hero.Turn - heroTurn, giant.Turn - giantTurn);
                Assert.AreEqual(adjacent ? 1 : 0, crushes, attempt);
                Assert.AreEqual(spendsLife ? 1 : 0, secondLifeUses, attempt);
                Assert.IsNull(hero.LastAttacker, attempt);
                Assert.AreEqual(CreatureState.Alive, hero.State, attempt);
                Assert.AreEqual(1, hero.HPCur, attempt);
                Assert.AreSame(spendsLife ? null : secondLife,
                    hero.Effects.FindEffectByID(EffectID.eid_Immortal), attempt);
                Assert.AreSame(removeProtection ? null : protection, remaining, attempt);
                if (!removeProtection) Assert.AreEqual(duration - 1, remaining.Duration, attempt);
                Assert.AreEqual(new ExtPoint(heroX, y), hero.Location, attempt);
                Assert.AreEqual(new ExtPoint(heroX + 1, y), giant.Location, attempt);
                Assert.AreEqual(heroTurn + 1, hero.Turn, attempt);
                // Other creatures can cause additional scheduler passes in one player turn.
                Assert.Greater(giant.Turn, giantTurn, attempt);
                Assert.AreEqual(TurnState.Wait, game.TurnState, attempt);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        // Printed pp. 24–26 and 46. Supply both carcasses in the village.
        [Test]
        public void FireDragonMeals_StackWithAshesAndOutlastRingRemoval()
        {
            int savedTurn, savedSatiety;
            using (new SeededEngine(58)) {
                using (var game = Start()) {
                    var hero = game.Player;
                    hero.Satiety = 1200;
                    Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Heat));
                    Assert.IsTrue(hero.HasAffect(EffectID.eid_Fire));
                    var ring = Supply(hero, "Ring_Ashes");

                    TakeFoodTestTurn(game, CreatureAction.caItemWear, ring);
                    Assert.AreEqual(1, hero.GetAbility(AbilityID.Resist_Heat));
                    Assert.IsFalse(hero.HasAffect(EffectID.eid_Fire));
                    TakeFoodTestTurn(game, CreatureAction.caItemRemove, ring);
                    Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Heat));
                    Assert.IsTrue(hero.HasAffect(EffectID.eid_Fire));

                    EatFireDragon(game);
                    Assert.AreEqual(1, hero.GetAbility(AbilityID.Resist_Heat));
                    TakeFoodTestTurn(game, CreatureAction.caItemWear, ring);
                    Assert.AreEqual(2, hero.GetAbility(AbilityID.Resist_Heat));
                    EatFireDragon(game);
                    Assert.AreEqual(3, hero.GetAbility(AbilityID.Resist_Heat));
                    savedTurn = hero.Turn;
                    savedSatiety = hero.Satiety;
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = Start(false)) {
                    var hero = game.Player;
                    var ring = hero.FindItem("Ring_Ashes");
                    Assert.AreEqual(savedTurn, hero.Turn);
                    Assert.AreEqual(savedSatiety, hero.Satiety);
                    Assert.IsNull(hero.FindItem("DeadBody"));
                    Assert.IsTrue(ring.InUse);
                    Assert.IsNotNull(hero.Body.GetOccupiedPart(ring));
                    Assert.AreEqual(3, hero.GetAbility(AbilityID.Resist_Heat));

                    TakeFoodTestTurn(game, CreatureAction.caItemRemove, ring);
                    Assert.IsFalse(ring.InUse);
                    Assert.IsNull(hero.Body.GetOccupiedPart(ring));
                    Assert.AreEqual(2, hero.GetAbility(AbilityID.Resist_Heat));
                    TestWorld.RunTurns(game, 10);
                    Assert.AreEqual(savedTurn + 11, hero.Turn);
                    Assert.AreEqual(savedSatiety - 11, hero.Satiety);
                    Assert.AreEqual(2, hero.GetAbility(AbilityID.Resist_Heat));
                    Assert.IsFalse(hero.HasAffect(EffectID.eid_Fire));
                    int hp = hero.HPCur;
                    TakeFoodTestTurn(game, CreatureAction.caItemUse, Supply(hero, "Scroll_Flame"));
                    Assert.AreEqual(hp, hero.HPCur, "dragon meals alone protect against Flame");
                    Assert.IsNull(hero.FindItem("Scroll_Flame"));
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = Start(false)) {
                    var hero = game.Player;
                    Assert.AreEqual(2, hero.GetAbility(AbilityID.Resist_Heat));
                    Assert.IsFalse(hero.FindItem("Ring_Ashes").InUse);
                    Assert.IsNull(hero.FindItem("DeadBody"));
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        // Printed pp. 18, 23–24, 48, 60. Isolate equipment bonuses from
        // acquisition and any special powers described only by the guide.
        [Test]
        public void LostEquipment_RestoresSlotsAndBonusesExactlyOnce()
        {
            string[] signs = { "WarVest", "KnowledgeHelm", "CrystalGloves", "NorseBoots", "Amulet_Might" };
            int armor, strength, equipped;
            using (var game = Start()) {
                var hero = game.Player;
                var leather = hero.FindItem("LeatherArmor");
                if (leather != null && leather.InUse) hero.RemoveItem(leather);
                armor = hero.ArmorClass;
                strength = hero.Strength;
                foreach (string sign in signs) {
                    var item = Supply(hero, sign);
                    hero.WearItem(item);
                    Assert.IsTrue(item.InUse, sign);
                    Assert.IsNotNull(hero.Body.GetOccupiedPart(item), sign);
                }
                equipped = hero.ArmorClass;
                Assert.Greater(equipped, armor);
                Assert.AreEqual(strength + 15, hero.Strength);
                Assert.AreSame(hero.FindItem("WarVest"), hero.Effects.FindEffectByID(EffectID.eid_Immunity).Source);
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = Start(false)) {
                var hero = game.Player;
                Assert.AreEqual(equipped, hero.ArmorClass);
                Assert.AreEqual(strength + 15, hero.Strength);
                var vest = hero.FindItem("WarVest");
                Assert.AreSame(vest, hero.Effects.FindEffectByID(EffectID.eid_Immunity).Source);
                Assert.AreSame(vest, hero.Effects.FindEffectByID(EffectID.eid_Regeneration).Source);
                foreach (string sign in signs) {
                    var item = hero.FindItem(sign);
                    Assert.IsTrue(item.InUse, sign);
                    Assert.IsNotNull(hero.Body.GetOccupiedPart(item), sign);
                    hero.RemoveItem(item);
                    Assert.IsFalse(item.InUse, sign);
                    Assert.IsNull(hero.Body.GetOccupiedPart(item), sign);
                }
                Assert.AreEqual(armor, hero.ArmorClass);
                Assert.AreEqual(strength, hero.Strength);
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Immunity));
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Regeneration));
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Invulnerable));
            }
        }

        // Printed pp. 18, 60 and 64. A worn effect must still have a source.
        [Test]
        public void Ethereality_PassesRockUntilRemovedAfterReload()
        {
            using (var game = Start()) {
                var hero = game.Player;
                int x = hero.PosX - 1, y = hero.PosY;
                var field = hero.CurrentField;
                Assert.IsNull(field.FindCreature(x, y));
                field.GetTile(x, y).Background = PlaceID.pid_Rock;
                Assert.IsFalse(hero.CanMove(field, x, y));
                var amulet = Supply(hero, "Amulet_Ethereality");
                hero.WearItem(amulet);
                Assert.IsTrue(hero.CanMove(field, x, y));
                Assert.AreSame(amulet, hero.Effects.FindEffectByID(EffectID.eid_Phase).Source);
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = Start(false)) {
                var hero = game.Player;
                var amulet = hero.FindItem("Amulet_Ethereality");
                Assert.AreSame(amulet, hero.Effects.FindEffectByID(EffectID.eid_Phase).Source);
                int x = hero.PosX - 1, y = hero.PosY;
                Assert.IsTrue(hero.CanMove(hero.CurrentField, x, y));
                hero.RemoveItem(amulet);
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Phase));
                Assert.IsFalse(hero.CanMove(hero.CurrentField, x, y));
            }
        }

        // Printed pp. 32, 46 and 63. The remake heals HP after curing.
        [Test]
        public void Withering_BlocksRejuvenationUntilCured()
        {
            int curedHP;
            using (var game = Start()) {
                var hero = game.Player;
                hero.HPCur = 3;
                hero.SetAbility(AbilityID.Resist_Poison, 0);
                TestWorld.ApplyEffect(hero, EffectID.eid_Withered);
                int vials = Count(hero, "Vial");
                hero.UseItem(Supply(hero, "Potion_Rejuvenation", ItemState.is_Blessed), null);
                Assert.AreEqual(3, hero.HPCur);
                Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Poison));
                Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Withered));
                Assert.AreEqual(vials + 1, Count(hero, "Vial"));
                hero.UseItem(Supply(hero, "Potion_Curing"), null);
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Withered));
                curedHP = hero.HPCur;
                Assert.That(curedHP, Is.InRange(4, hero.HPMax_Renamed));
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = Start(false)) {
                var hero = game.Player;
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Withered));
                Assert.AreEqual(curedHP, hero.HPCur);
                // Normal Curing can heal every missing HP. Repeat the original injury for Rejuvenation.
                hero.HPCur = 3;
                TestWorld.ApplyEffect(hero, EffectID.eid_Poisoned);
                Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Poisoned));
                hero.UseItem(Supply(hero, "Potion_Rejuvenation", ItemState.is_Blessed), null);
                Assert.AreEqual(hero.HPMax_Renamed, hero.HPCur);
                Assert.AreEqual(100, hero.GetAbility(AbilityID.Resist_Poison));
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Poisoned));
                hero.UseItem(Supply(hero, "Potion_Rejuvenation", ItemState.is_Cursed), null);
                Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Poison));
            }
        }

        // Printed p. 36. Hit a tree on this field, unlike the edge control.
        [Test]
        public void Polymorph_TreeBecomesOneFalerynAndStopsTheRay()
        {
            using (new SeededEngine(36))
            using (var game = Start()) {
                var hero = game.Player;
                var field = hero.CurrentField;
                int x = hero.PosX - 1, y = hero.PosY;
                for (int i = x - 1; i <= x; ++i) {
                    Assert.IsNull(field.FindCreature(i, y));
                    field.GetTile(i, y).Background = PlaceID.pid_Floor;
                    field.GetTile(i, y).Foreground = PlaceID.pid_Tree;
                }
                int before = field.Creatures.Count;
                var wand = Supply(hero, "Wand_Polymorph");
                wand.Bonus = 2;
                var host = (TestHost)GlobalVars.nwrHost;
                game.DoPlayerAction(CreatureAction.caItemUse, wand.UID);
                Assert.AreSame(wand, host.PendingTarget.Source);
                host.AnswerDirection(Directions.DtWest);
                Assert.IsNull(host.PendingTarget);
                Assert.AreEqual(1, wand.Bonus);
                Assert.AreEqual(before + 1, field.Creatures.Count);
                Assert.AreEqual(game.FindDataEntry("Faleryn").GUID, field.FindCreature(x, y).CLSID);
                Assert.AreNotEqual(PlaceID.pid_Tree, field.GetTile(x, y).ForeBase);
                Assert.AreEqual(PlaceID.pid_Tree, field.GetTile(x - 1, y).ForeBase);
                Assert.IsNull(field.FindCreature(x - 1, y));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
