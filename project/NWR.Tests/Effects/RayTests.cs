using System;
using System.Collections.Generic;
using BSLib;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Universe;
using ZRLib.Core;
using ZRLib.Grammar;

namespace NWR.Tests.Effects
{
    [TestFixture]
    public class RayTests
    {
        // The slot 8 Viking faces west along a controlled lane. Inspect impact
        // before the next world tick can move the targets or regenerate HP.
        private static NWGameSpace Start()
        {
            string root = AppDomain.CurrentDomain.BaseDirectory;
            var game = HarnessBootstrap.Init(root);
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            var hero = game.Player;
            var field = hero.CurrentField;
            for (int i = 1; i <= 4; i++) {
                Assert.IsNull(field.FindCreature(hero.PosX - i, hero.PosY));
                var tile = field.GetTile(hero.PosX - i, hero.PosY);
                tile.Background = PlaceID.pid_Floor;
                tile.Foreground = PlaceID.pid_Undefined;
            }
            return game;
        }

        private static NWCreature Rat(Player hero, int distance)
        {
            var rat = hero.CurrentField.AddCreature(hero.PosX - distance, hero.PosY, hero.Space.FindDataEntry("Rat").GUID);
            rat.HPMax = rat.HPCur = 100;
            return rat;
        }

        private static void AimWest(NWGameSpace game, string sign)
        {
            var item = TestWorld.SpawnItem(game.Player, sign, 1, true);
            item.State = ItemState.is_Normal;
            if (item.Kind == ItemKind.ik_Wand) item.Bonus = 2;
            var host = (TestHost)GlobalVars.nwrHost;
            game.DoPlayerAction(CreatureAction.caItemUse, item.UID);
            Assert.AreSame(item, host.PendingTarget.Source);
            host.AnswerDirection(Directions.DtWest);
            Assert.IsNull(host.PendingTarget);
            if (item.Kind == ItemKind.ik_Wand) Assert.AreEqual(1, item.Bonus);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static Item PlaceSoulRing(Player hero, string position)
        {
            var ring = hero.FindItem("Ring_SoulTrapping");
            Assert.AreEqual(0, ring.Bonus);
            if (ring.InUse) hero.RemoveItem(ring);
            if (position == "worn") hero.WearItem(ring);
            if (position == "dropped") hero.DropItem(ring);
            if (position == "bagged")
                Assert.IsTrue(hero.PutInBag(TestWorld.SpawnItem(hero, "RedBag", 1, true), ring));
            Assert.AreEqual(position == "worn", ring.InUse);
            return ring;
        }

        private static void CheckSoulRing(Player hero, string position, int soul)
        {
            int id = GlobalVars.iid_SoulTrapping_Ring;
            Item ring;
            if (position == "bagged") ring = (Item)hero.FindItem("RedBag").Contents.FindByCLSID(id);
            else if (position == "dropped") ring = (Item)hero.CurrentField.Items.FindByCLSID(id);
            else ring = hero.FindItem("Ring_SoulTrapping");
            Assert.AreEqual(position == "worn", ring.InUse);
            Assert.AreEqual(soul, ring.Bonus);
        }

        // ITEM-13, #122. Characterize the physical throw separately from
        // directed use. A physical kill earns either HP or a soul.
        [Test]
        public void BlackGem_ThrowResolvesOnceWithoutCastingFromTheVictim()
        {
            CheckThrow("FlintKnife", "worn", 5);
            CheckThrow("BlackGem", "worn", 5, breaks: true);
            CheckThrow("BlackGem", "loose", 5, breaks: true);
            foreach (string position in new[] { "worn", "loose", "bagged", "dropped" })
            foreach (int hp in new[] { 5, 500 })
                CheckThrow("BlackGem", position, hp);
        }

        [Test]
        public void BlackGem_MissStopsAtFirstBodyWithoutDrainingEitherCreature()
        {
            CheckSurvivingTarget(secondLife: false);
        }

        [Test]
        public void BlackGem_SecondLifePreventsKillCreditAndDrain()
        {
            CheckSurvivingTarget(secondLife: true);
        }

        private static void CheckSurvivingTarget(bool secondLife)
        {
            using var seed = new SeededEngine(59);
            using var game = Start();
            var hero = game.Player;
            var ring = PlaceSoulRing(hero, "worn");
            if (hero.PrimaryWeapon != null) hero.RemoveItem(hero.PrimaryWeapon);
            var front = Rat(hero, 2);
            var behind = Rat(hero, 3);
            hero.Strength = 34;
            hero.Luck = 10;
            hero.Level = 1;
            if (secondLife) {
                front.AddEffect(EffectID.eid_Immortal, ItemState.is_Normal, EffectAction.ea_Persistent, 10, "");
            } else {
                front.ArmorClass = 100;
            }
            front.HPCur = behind.HPCur = 1;
            var gem = TestWorld.SpawnItem(hero, "BlackGem", 1, true);
            gem.State = ItemState.is_Normal;
            gem.Bonus = 0;
            hero.WearItem(gem);
            hero.HPCur = 10;
            int xp = hero.Experience, maximum = hero.HPMax_Renamed;
            using (new SeededEngine(61)) game.DoPlayerAction(CreatureAction.caAttackShoot, Directions.DtWest);
            Assert.AreEqual(TurnState.Done, game.TurnState);
            Assert.AreSame(hero, front.LastAttacker);
            Assert.IsNull(behind.LastAttacker);
            Assert.AreEqual(CreatureState.Alive, front.State);
            Assert.IsNull(front.Effects.FindEffectByID(EffectID.eid_Immortal));
            Assert.AreEqual(1, front.HPCur);
            Assert.AreEqual(1, behind.HPCur);
            Assert.AreEqual(10, hero.HPCur);
            Assert.AreEqual(maximum, hero.HPMax_Renamed);
            Assert.AreEqual(xp, hero.Experience);
            Assert.AreEqual(0, ring.Bonus);
            Assert.IsNull(((TestHost)GlobalVars.nwrHost).PendingTarget);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void BlackGem_WornRingOnlyDivertsEligibleVictims()
        {
            foreach (var scenario in new[] { "daemon", "same soul", "protected", "next action" }) {
                using var seed = new SeededEngine(59);
                using var game = Start();
                var hero = game.Player;
                var ring = PlaceSoulRing(hero, "worn");
                if (hero.PrimaryWeapon != null) hero.RemoveItem(hero.PrimaryWeapon);
                hero.Strength = 34;
                hero.Luck = 10;
                hero.Level = 20; // Isolate the gem from Emanon's level-up reward.
                var enemy = scenario == "daemon"
                    ? hero.CurrentField.AddCreature(hero.PosX - 3, hero.PosY, game.FindDataEntry("Emanon").GUID)
                    : Rat(hero, 3);
                enemy.ArmorClass = 0;
                enemy.HPCur = 1;
                if (scenario == "protected" || scenario == "next action") {
                    var thokk = hero.CurrentField.AddCreature(hero.PosX - 4, hero.PosY, GlobalVars.cid_Thokk);
                    thokk.Death("", hero);
                    Assert.IsTrue(game.ThokkRemovalPending);
                } else {
                    ring.Bonus = game.FindDataEntry("Rat").GUID;
                }
                int soul = ring.Bonus;
                var gem = TestWorld.SpawnItem(hero, "BlackGem", 1, true);
                gem.State = ItemState.is_Normal;
                gem.Bonus = 0;
                hero.WearItem(gem);
                hero.HPCur = 10;
                using (new SeededEngine(61)) {
                    // Protection lasts through the current action, then expires
                    // when the player chooses another command with the ring on.
                    if (scenario == "protected") hero.ShootToDir(Directions.DtWest);
                    else game.DoPlayerAction(CreatureAction.caAttackShoot, Directions.DtWest);
                }
                Assert.AreEqual(CreatureState.Dead, enemy.State, scenario);
                Assert.AreEqual(scenario == "next action" ? enemy.CLSID : soul, ring.Bonus, scenario);
                int gain = scenario == "daemon" ? 1 : 0;
                Assert.AreEqual(30 + gain, hero.HPMax, scenario);
                Assert.AreEqual(10 + gain, hero.HPCur, scenario);
                var messages = ((TestHost)GlobalVars.nwrHost).Messages;
                Assert.AreEqual(gain, messages.FindAll(m => m == BaseLocale.GetStr(RS.rs_BlackGemVitality)).Count);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        private static void CheckThrow(string sign, string position, int hp, bool breaks = false)
        {
            using (new SeededEngine(59))
            using (var game = Start()) {
                var hero = game.Player;
                var ring = PlaceSoulRing(hero, position);
                if (hero.PrimaryWeapon != null) hero.RemoveItem(hero.PrimaryWeapon);
                hero.Strength = 34;
                hero.Luck = 10;
                hero.Level = 1;
                var rat = Rat(hero, 3);
                rat.HPCur = rat.HPMax = hp;
                var impact = rat.Location;
                var weapon = TestWorld.SpawnItem(hero, sign, 1, true);
                weapon.Bonus = 0;
                weapon.State = ItemState.is_Normal;
                var host = (TestHost)GlobalVars.nwrHost;
                hero.WearItem(weapon);
                bool promptedOnWear = host.PendingTarget != null;
                Assert.AreSame(weapon, hero.PrimaryWeapon);
                hero.HPCur = 10;
                int turn = hero.Turn, xp = hero.Experience, weaponId = weapon.CLSID;
                bool killed = hp == 5;
                int gain = sign == "BlackGem" && killed && position != "worn" ? 1 : 0;
                int soul = killed && position == "worn" ? rat.CLSID : 0;
                // Seed 2 breaks the gem only if the pre-breakage roll is preserved.
                using (new SeededEngine(breaks ? 2 : 61)) {
                    game.DoPlayerAction(CreatureAction.caAttackShoot, Directions.DtWest);
                    Console.WriteLine("Thrown {0} {1} vs {2}, rat {3}/{4}, XP +{5}, ring {6}, breaks {7}",
                        sign, position, hp, rat.State, rat.HPCur, hero.Experience - xp, ring.Bonus, breaks);
                    Assert.AreSame(hero, rat.LastAttacker);
                    Assert.AreEqual(killed ? CreatureState.Dead : CreatureState.Alive, rat.State);
                    if (!killed) Assert.AreEqual(307, rat.HPCur);
                    Assert.AreEqual(xp + (killed ? 2 : 0), hero.Experience);
                    Assert.AreEqual(soul, ring.Bonus);
                    Assert.AreEqual(10 + gain, hero.HPCur);
                    Assert.AreEqual(30 + gain, hero.HPMax_Renamed);
                    Assert.AreSame(breaks ? null : weapon, hero.CurrentField.Items.FindByCLSID(weaponId));
                    if (!breaks) Assert.AreSame(hero.CurrentField, weapon.Owner);
                    Assert.IsNull(hero.PrimaryWeapon);
                    Assert.AreEqual(turn, hero.Turn);
                    Assert.AreEqual(TurnState.Done, game.TurnState);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                    Assert.IsFalse(promptedOnWear);
                    Assert.IsNull(host.PendingTarget);
                    game.ProcessGameStep();
                }
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.AreEqual(16 + gain, hero.HPCur);
                game.SaveGame(SaveLoadScenarios.TestSlot);
                game.LoadGame(SaveLoadScenarios.TestSlot);
                hero = game.Player;
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.AreEqual(16 + gain, hero.HPCur);
                Assert.AreEqual(30 + gain, hero.HPMax_Renamed);
                Assert.AreEqual(xp + (killed ? 2 : 0), hero.Experience);
                CheckSoulRing(hero, position, soul);
                Assert.IsNull(hero.FindItem(sign));
                var floor = (Item)hero.CurrentField.Items.FindByCLSID(weaponId);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                if (breaks) {
                    Assert.IsNull(floor);
                    return;
                }
                Assert.AreEqual(impact, floor.Location);
                Assert.AreSame(hero.CurrentField, floor.Owner);
                Assert.IsFalse(floor.InUse);
                Assert.AreEqual(1, floor.Count);
                Assert.IsNull(hero.CurrentField.FindCreature(impact.X, impact.Y));
                hero.TransferTo(hero.LayerID, hero.CurrentField.Coords.X, hero.CurrentField.Coords.Y,
                    impact.X, impact.Y, StaticData.MapArea, true, false);
                game.DoPlayerAction(CreatureAction.caItemPickup, floor.UID);
                game.ProcessGameStep();
                Assert.AreSame(hero, floor.Owner);
                Assert.AreSame(floor, hero.FindItem(sign));
                Assert.AreEqual(1, floor.Count);
                Assert.IsNull(hero.CurrentField.Items.FindByCLSID(floor.CLSID));
                game.SaveGame(SaveLoadScenarios.TestSlot);
                game.LoadGame(SaveLoadScenarios.TestSlot);
                hero = game.Player;
                Assert.AreEqual(1, hero.FindItem(sign).Count);
                Assert.IsNull(hero.CurrentField.Items.FindByCLSID(weaponId));
                if (sign == "BlackGem" && position == "loose" && killed) {
                    var recovered = hero.FindItem(sign);
                    hero.WearItem(recovered);
                    var second = hero.CurrentField.AddCreature(hero.PosX + 2, hero.PosY, game.FindDataEntry("Rat").GUID);
                    second.HPCur = 1;
                    int before = hero.HPCur;
                    using (new SeededEngine(61)) game.DoPlayerAction(CreatureAction.caAttackShoot, Directions.DtEast);
                    Assert.AreEqual(CreatureState.Dead, second.State);
                    Assert.AreEqual(32, hero.HPMax);
                    Assert.AreEqual(before + 1, hero.HPCur);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void BlackGem_PlayerHitDoesNotPromptForDirectionOrRerollBreakage()
        {
            foreach (int seed in new[] { 4, 61 })
            using (new SeededEngine(76))
            using (var game = Start()) {
                var hero = game.Player;
                var guard = hero.CurrentField.AddCreature(hero.PosX - 3, hero.PosY, GlobalVars.cid_Guardsman);
                hero.HPMax = hero.HPCur = 500;
                hero.ArmorClass = seed == 4 ? 300 : 0;
                guard.Strength = 34;
                guard.Luck = 10;
                guard.Level = 1;
                if (guard.PrimaryWeapon != null) guard.RemoveItem(guard.PrimaryWeapon);
                int id = game.FindDataEntry("BlackGem").GUID;
                var gem = Item.CreateItem(guard, id, true);
                gem.State = ItemState.is_Normal;
                gem.Bonus = 0;
                gem.Count = 1;
                guard.WearItem(gem);
                Assert.AreSame(gem, guard.PrimaryWeapon);
                int turn = hero.Turn;
                using (new SeededEngine(seed)) guard.ShootTo(hero, gem);
                Assert.IsNull(((TestHost)GlobalVars.nwrHost).PendingTarget);
                Assert.AreEqual(turn, hero.Turn);
                Assert.AreEqual(seed == 4 ? 500 : 289, hero.HPCur);
                Assert.AreSame(seed == 4 ? null : gem, hero.CurrentField.Items.FindByCLSID(id));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        // ITEM-12. Directed inventory use still requests a direction.
        [Test]
        public void BlackGem_DirectedUseCapsHealingAndDivertsEligibleKills()
        {
            foreach (string position in new[] { "worn", "loose", "bagged", "dropped" })
            foreach (int hp in new[] { 5, 500 })
            using (new SeededEngine(59))
            using (var game = Start()) {
                var hero = game.Player;
                var ring = PlaceSoulRing(hero, position);
                bool carried = position == "worn" || position == "loose";
                Assert.AreEqual(carried, hero.FindItem("Ring_SoulTrapping") != null);
                var rat = Rat(hero, 3);
                rat.HPCur = rat.HPMax = hp;
                hero.HPCur = 10;
                int max = hero.HPMax_Renamed, xp = hero.Experience;
                int turn = hero.Turn;
                using (new SeededEngine(61)) AimWest(game, "BlackGem");
                bool killed = hp == 5;
                Assert.AreEqual(killed ? CreatureState.Dead : CreatureState.Alive, rat.State);
                int drained = killed ? hp : hp - rat.HPCur;
                if (!killed) Assert.That(drained, Is.InRange(25, 40));
                Assert.AreEqual(Math.Min(max, 10 + (killed && position == "worn" ? 0 : drained)), hero.HPCur);
                Assert.AreEqual(max, hero.HPMax_Renamed);
                Assert.AreEqual(xp, hero.Experience);
                int soul = killed && position == "worn" ? rat.CLSID : 0;
                Assert.AreEqual(soul, ring.Bonus);
                Assert.IsNotNull(hero.FindItem("BlackGem"));
                Console.WriteLine("Directed gem {0} vs {1}, drained {2}, hero {3}/{4}",
                    position, hp, drained, hero.HPCur, max);
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, hero.Turn);
                int after = hero.HPCur;
                Assert.LessOrEqual(after, max);
                game.SaveGame(SaveLoadScenarios.TestSlot);
                game.LoadGame(SaveLoadScenarios.TestSlot);
                hero = game.Player;
                Assert.AreEqual(after, hero.HPCur);
                Assert.AreEqual(max, hero.HPMax_Renamed);
                Assert.AreEqual(1, hero.FindItem("BlackGem").Count);
                CheckSoulRing(hero, position, soul);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        // #155. Observe healing at impact, before ordinary turn recovery.
        // Preserve the distinction between a lethal roll and an actual death.
        [Test]
        public void BlackGem_DirectedSecondLifeBarrierAndDrainingControls()
        {
            foreach (string mode in new[] { "second life", "worn", "barrier", "lethal", "draining", "daemon" })
            using (new SeededEngine(59))
            using (var game = Start()) {
                var hero = game.Player;
                bool protectedTarget = mode == "second life" || mode == "worn";
                var ring = PlaceSoulRing(hero, mode == "worn" || mode == "daemon" ? "worn" : "dropped");
                if (mode == "draining") {
                    var drain = TestWorld.SpawnItem(hero, "Ring_Draining", 1, true);
                    drain.State = ItemState.is_Normal;
                    hero.WearItem(drain);
                    TestWorld.RunTurns(game, 1);
                    Assert.AreEqual(29, hero.HPMax_Renamed);
                }
                if (mode == "daemon") hero.Level = 20;
                var rat = mode == "daemon"
                    ? hero.CurrentField.AddCreature(hero.PosX - 3, hero.PosY, game.FindDataEntry("Emanon").GUID)
                    : Rat(hero, 3);
                int hp = mode == "draining" ? 500 : 5;
                rat.HPMax = rat.HPCur = hp;
                if (protectedTarget)
                    rat.AddEffect(EffectID.eid_Immortal, ItemState.is_Normal, EffectAction.ea_Persistent, 10, "");
                if (mode == "barrier") hero.CurrentField.GetTile(hero.PosX - 1, hero.PosY).Foreground = PlaceID.pid_WallN;
                int turn = hero.Turn, xp = hero.Experience;
                hero.HPCur = 10;
                using (new SeededEngine(61)) AimWest(game, "BlackGem");
                Console.WriteLine("Directed gem {0}: target {1} {2} to {3}, user {4}/{5}, XP change {6}",
                    mode, rat.State, hp, rat.HPCur, hero.HPCur, hero.HPMax_Renamed, hero.Experience - xp);
                bool killed = mode == "lethal" || mode == "daemon";
                Assert.AreEqual(killed ? CreatureState.Dead : CreatureState.Alive, rat.State);
                Assert.AreEqual(killed ? 15 : mode == "draining" ? 29 : 10, hero.HPCur);
                Assert.AreEqual(xp, hero.Experience);
                Assert.AreEqual(0, ring.Bonus);
                if (protectedTarget) {
                    Assert.IsNull(rat.Effects.FindEffectByID(EffectID.eid_Immortal));
                    Assert.AreEqual(hp, rat.HPCur);
                }
                if (mode == "barrier") {
                    Assert.AreEqual(hp, rat.HPCur);
                    Assert.AreEqual(10, hero.HPCur);
                }
                if (mode == "draining") {
                    Assert.Less(rat.HPCur, hp);
                    Assert.LessOrEqual(hero.HPCur, hero.HPMax_Renamed);
                }
                Assert.AreEqual(1, hero.FindItem("BlackGem").Count);
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, hero.Turn);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void BlackGem_CancellingDirectionLeavesGemAndTargetIntact()
        {
            using var seed = new SeededEngine(59);
            using var game = Start();
            var hero = game.Player;
            var rat = Rat(hero, 3);
            var gem = TestWorld.SpawnItem(hero, "BlackGem", 1, true);
            gem.State = ItemState.is_Normal;
            var host = (TestHost)GlobalVars.nwrHost;
            int turn = hero.Turn;
            game.DoPlayerAction(CreatureAction.caItemUse, gem.UID);
            Assert.AreSame(gem, host.PendingTarget.Source);
            host.CancelTarget();
            Assert.IsNull(host.PendingTarget);
            Assert.AreEqual(100, rat.HPCur);
            Assert.AreSame(gem, hero.FindItem("BlackGem"));
            game.ProcessGameStep();
            Assert.AreEqual(turn, hero.Turn);
            Assert.AreEqual(TurnState.Wait, game.TurnState);
            game.DoPlayerAction(CreatureAction.caItemUse, gem.UID);
            host.AnswerDirection(Directions.DtZenith);
            Assert.AreEqual(TurnState.Wait, game.TurnState);
            Assert.AreEqual(100, rat.HPCur);
            Assert.AreSame(gem, hero.FindItem("BlackGem"));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        // WAND-06. The same village guard can be an escort or an enemy.
        // Keep a susceptible hostile control to isolate resistance from loyalty.
        [Test]
        public void Hastening_SpendsChargeAndPreservesAllegianceThroughReloadAndExpiry()
        {
            CheckHastening(ally: true, resistant: false);
            CheckHastening(ally: false, resistant: true);
            CheckHastening(ally: false, resistant: false);
        }

        private static void CheckHastening(bool ally, bool resistant)
        {
            const EffectID speedup = EffectID.eid_Speedup;
            const string sign = "Wand_Hastening";
            int speed, duration, magnitude;
            ExtPoint position;
            var reaction = ally ? Reaction.Ally : Reaction.Hostile;
            using (new SeededEngine(69))
            using (var game = Start()) {
                var hero = game.Player;
                hero.Alignment = Alignment.am_Lawful_Good;
                var guard = (NWCreature)hero.CurrentField.FindCreature(34, 11);
                Assert.AreEqual(GlobalVars.cid_Guardsman, guard.CLSID);
                if (ally) hero.RecruitMercenary(guard, guard, false);
                Assert.AreEqual(ally, guard.Mercenary);
                guard.Alignment = ally ? Alignment.am_Lawful_Good : Alignment.am_Lawful_Evil;
                guard.SetAbility(AbilityID.Resist_HasteningRay, resistant ? 100 : 0);
                Assert.AreEqual(reaction, guard.GetReaction(hero));
                speed = guard.Speed;
                var wand = TestWorld.SpawnItem(hero, sign, 1, true);
                wand.State = ItemState.is_Normal;
                wand.Bonus = 2;
                var host = (TestHost)GlobalVars.nwrHost;
                game.DoPlayerAction(CreatureAction.caItemUse, wand.UID);
                Assert.AreSame(wand, host.PendingTarget.Source);
                Assert.AreEqual(EffectID.eid_Hastening, host.PendingTarget.EffID);
                Assert.AreEqual(1, wand.Bonus);
                Assert.IsNull(guard.Effects.FindEffectByID(speedup));
                host.AnswerCreatureTarget(guard);
                Assert.IsNull(host.PendingTarget);
                var boost = guard.Effects.FindEffectByID(speedup);
                Assert.AreEqual(resistant, boost == null);
                if (!resistant) {
                    Assert.That(boost.Duration, Is.InRange(30, 50));
                    Assert.That(boost.Magnitude, Is.InRange(3, 10));
                }
                Assert.AreEqual(speed + (boost?.Magnitude ?? 0), guard.Speed);
                int initial = boost?.Duration ?? 0, start = guard.Turn;
                game.ProcessGameStep();
                Assert.AreEqual(1, hero.Turn);
                Assert.AreEqual(reaction, guard.GetReaction(hero));
                Assert.IsNull(hero.Effects.FindEffectByID(speedup));
                position = guard.Location;
                duration = boost?.Duration ?? 0;
                magnitude = boost?.Magnitude ?? 0;
                // A fast target can take multiple turns during one player step.
                Assert.Greater(guard.Turn, start);
                if (!resistant) Assert.AreEqual(initial - (guard.Turn - start), duration);
                game.SaveGame(SaveLoadScenarios.TestSlot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                var guard = (NWCreature)hero.CurrentField.FindCreature(position.X, position.Y);
                Assert.AreEqual(GlobalVars.cid_Guardsman, guard.CLSID);
                Assert.AreEqual(1, hero.FindItem(sign).Bonus);
                Assert.AreEqual(1, hero.Turn);
                Assert.AreEqual(ally, guard.Mercenary);
                Assert.AreEqual(reaction, guard.GetReaction(hero));
                Assert.AreEqual(resistant ? 100 : 0, guard.GetAbility(AbilityID.Resist_HasteningRay));
                var boost = guard.Effects.FindEffectByID(speedup);
                Assert.AreEqual(resistant, boost == null);
                Assert.AreEqual(speed + magnitude, guard.Speed);
                // Tick only the guard's effects so combat cannot end the experiment.
                if (!resistant) {
                    Assert.AreEqual(duration, boost.Duration);
                    Assert.AreEqual(magnitude, boost.Magnitude);
                    for (int i = 1; i < duration; i++) guard.Effects.Execute();
                    Assert.AreSame(boost, guard.Effects.FindEffectByID(speedup));
                    Assert.AreEqual(1, boost.Duration);
                    guard.Effects.Execute();
                }
                Assert.IsNull(guard.Effects.FindEffectByID(speedup));
                Assert.AreEqual(speed, guard.Speed);
                Assert.AreEqual(reaction, guard.GetReaction(hero));
                Assert.AreEqual(ally, guard.Mercenary);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        private static void CheckPack(NWCreature target, string form, bool dropped)
        {
            Assert.AreEqual(form, target.Entry.Sign);
            var field = target.CurrentField;
            foreach (string sign in new[] { "Ring_Ashes", "Ring_Immunity", "Wand_Restoration" }) {
                var pack = target.FindItem(sign);
                Item floor = null;
                for (int i = 0; i < field.Items.Count; ++i) {
                    var item = field.Items[i];
                    if (item.Location.Equals(target.Location) && item.Entry.Sign == sign) {
                        Assert.IsNull(floor, sign);
                        floor = item;
                    }
                }
                Assert.IsNull(dropped ? pack : floor, sign);
                var found = dropped ? floor : pack;
                Assert.IsNotNull(found, sign);
                Assert.AreSame(dropped ? (object)field : target, found.Owner);
                Assert.IsFalse(found.InUse);
                Assert.IsNull(target.Body.GetOccupiedPart(found));
                if (sign == "Wand_Restoration") Assert.AreEqual(3, found.Bonus);
                if (sign == "Ring_Immunity") Assert.AreEqual(ItemState.is_Cursed, found.State);
            }
            Assert.AreEqual(0, target.GetAbility(AbilityID.Resist_Heat));
            Assert.AreEqual(0, target.GetAbility(AbilityID.Resist_Poison));
            Assert.AreEqual(target.Entry.AC, target.ArmorClass);
        }

        private static void PolymorphGuard(string form, bool dropped)
        {
            const int slot = SaveLoadScenarios.TestSlot;
            using (var game = Start()) {
                var hero = game.Player;
                var field = hero.CurrentField;
                var guard = field.AddCreature(hero.PosX - 1, hero.PosY, GlobalVars.cid_Guardsman);
                Assert.IsNotNull(guard);
                var ashes = Item.CreateItem(guard, game.FindDataEntry("Ring_Ashes").GUID, true);
                var immunity = Item.CreateItem(guard, game.FindDataEntry("Ring_Immunity").GUID, true);
                immunity.State = ItemState.is_Cursed;
                guard.WearItem(ashes);
                guard.WearItem(immunity);
                Assert.AreEqual(1, guard.GetAbility(AbilityID.Resist_Heat));
                Assert.AreEqual(1, guard.GetAbility(AbilityID.Resist_Poison));
                var wand = Item.CreateItem(guard, game.FindDataEntry("Wand_Restoration").GUID, true);
                wand.Bonus = 3;
                // Both forms live in the village. Only the Gnome can carry a pack.
                int id = game.FindDataEntry(form).GUID;
                Assert.IsTrue(field.ValidCreatures.Contains(id));
                field.ValidCreatures.Clear();
                field.ValidCreatures.Add(id);
                AimWest(game, "Wand_Polymorph");
                CheckPack(guard, form, dropped);
                game.SaveGame(slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = HarnessBootstrap.Init(AppDomain.CurrentDomain.BaseDirectory)) {
                game.LoadGame(slot);
                var hero = game.Player;
                var target = (NWCreature)hero.CurrentField.FindCreature(hero.PosX - 1, hero.PosY);
                Assert.IsNotNull(target);
                CheckPack(target, form, dropped);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void Polymorph_ItemUserKeepsPackWithoutWornBonusesAfterReload()
        {
            using (new SeededEngine(48)) PolymorphGuard("Gnome", false);
        }

        [Test]
        public void Polymorph_RatDropsPackWithoutWornBonusesAfterReload()
        {
            using (new SeededEngine(48)) PolymorphGuard("Rat", true);
        }

        // #91 / G19. Probe two successive impacts before any recovery or movement.
        // The command and the underlying ability currently behave differently.
        [Test]
        public void ReflectSpell_LeavesBothFireRaysOnHeroWhileRayReflectRedirectsDamage()
        {
            foreach (bool grantAbility in new[] { false, true }) {
                using (new SeededEngine(91))
                using (var game = Start())
                using (var aim = new EffectExt()) {
                    var hero = game.Player;
                    hero.SetSkill(SkillID.Sk_Spellcasting, 5);
                    hero.MPMax = hero.MPCur = 11;
                    game.DoPlayerAction(CreatureAction.caSpellUse, (int)EffectID.eid_Reflect);
                    Assert.AreEqual(0, hero.MPCur);
                    Assert.AreEqual(0, hero.GetAbility(AbilityID.Ab_RayReflect));
                    if (grantAbility) hero.SetAbility(AbilityID.Ab_RayReflect, 1);

                    var field = hero.CurrentField;
                    var guard = (NWCreature)field.FindCreature(hero.PosX + 1, hero.PosY);
                    Assert.AreEqual(GlobalVars.cid_Guardsman, guard.CLSID);
                    guard.HPMax = guard.HPCur = 100;
                    hero.HPMax = hero.HPCur = 100;
                    var hit = grantAbility ? guard : hero;
                    var spared = grantAbility ? hero : guard;
                    var behind = Rat(hero, 1);
                    var wand = Item.CreateItem(guard, game.FindDataEntry("Wand_Fire").GUID, true);
                    wand.State = ItemState.is_Normal;
                    wand.Bonus = 2;
                    aim.ReqParams = new EffectParams(EffectParams.ep_Direction);
                    aim.SetParam(EffectParams.ep_Direction, Directions.DtWest);
                    for (int i = 1; i <= 2; i++) {
                        int hp = hit.HPCur, ratHP = behind.HPCur;
                        guard.UseItem(wand, aim);
                        Assert.AreEqual(2 - i, wand.Bonus);
                        Assert.That(hp - hit.HPCur, Is.InRange(6, 21));
                        Assert.AreEqual(100, spared.HPCur);
                        if (grantAbility) Assert.AreEqual(ratHP, behind.HPCur);
                        else Assert.That(ratHP - behind.HPCur, Is.InRange(6, 21));
                    }
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void OffensiveWands_AbsorptionStopsDamageAndStatusBeforeResistance()
        {
            foreach (var sign in new[] { "Wand_Fire", "Wand_Ice", "Wand_Flaying", "Wand_Stoning" }) {
                using (new SeededEngine(69))
                using (var game = Start()) {
                    var first = Rat(game.Player, 1);
                    var behind = Rat(game.Player, 2);
                    first.HPCur = 30;
                    first.SetAbility(AbilityID.Ab_RayAbsorb, 1);
                    first.SetAbility(AbilityID.Resist_Ray, 1);
                    AimWest(game, sign);
                    Assert.AreEqual(40, first.HPCur, sign);
                    Assert.AreEqual(100, behind.HPCur, sign);
                    foreach (var target in new[] { first, behind }) {
                        Assert.IsNull(target.Effects.FindEffectByID(EffectID.eid_Stoning), sign);
                        Assert.IsNull(target.Effects.FindEffectByID(EffectID.eid_Ice), sign);
                    }
                }
            }
        }

        [Test]
        public void FireWand_InterveningRatTakesBothHitsOnMirrorShieldReturn()
        {
            using (new SeededEngine(69))
            using (var game = Start()) {
                var hero = game.Player;
                var rat = Rat(hero, 1);
                var mirror = Rat(hero, 2);
                var behind = Rat(hero, 3);
                var shield = Item.CreateItem(mirror, game.FindDataEntry("MirrorShield").GUID, true);
                shield.InUse = true;
                Assert.AreSame(shield, mirror.GetItemByEquipmentKind(BodypartType.bp_LHand));
                hero.HPMax = hero.HPCur = 100;
                var rec = EffectsData.dbEffects[(int)EffectID.eid_Fire];
                var saved = rec.Magnitude;
                try {
                    rec.Magnitude = new MNXRange(3, 3);
                    AimWest(game, "Wand_Fire");
                } finally {
                    rec.Magnitude = saved;
                }
                Assert.AreEqual(100, behind.HPCur);
                Assert.AreEqual(100, mirror.HPCur);
                string hit = BaseLocale.Format(RS.rs_CreatureIncinerated, new object[]{ rat.Name });
                Assert.AreEqual(2, ((TestHost)GlobalVars.nwrHost).Messages.FindAll(m => m == hit).Count);
                Assert.That(rat.HPCur, Is.InRange(58, 88));
                Assert.That(hero.HPCur, Is.InRange(79, 94));
            }
        }

        [Test]
        public void FireVision_OneTileReflectsWithoutRangeForAReturn()
        {
            using (new SeededEngine(69))
            using (var game = Start())
            using (var aim = new EffectExt()) {
                var hero = game.Player;
                var mirror = Rat(hero, 1);
                mirror.SetAbility(AbilityID.Ab_RayReflect, 1);
                int hp = hero.HPCur;
                aim.ReqParams = new EffectParams(EffectParams.ep_Direction);
                aim.SetParam(EffectParams.ep_Direction, Directions.DtWest);
                EffectsFactory.e_FireVision(EffectID.eid_FireVision, hero, null, ItemState.is_Normal, InvokeMode.im_Use, aim);
                Assert.AreEqual(100, mirror.HPCur);
                Assert.AreEqual(hp, hero.HPCur);
                CollectionAssert.Contains(((TestHost)GlobalVars.nwrHost).Messages,
                    BaseLocale.Format(RS.rs_RayReflected, new object[]{ mirror.Name }));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void FireWand_HitsAdjacentRatAndContinuesWithoutBurningCaster()
        {
            using (new SeededEngine(69))
            using (var game = Start()) {
                var hero = game.Player;
                int hp = hero.HPCur;
                var near = Rat(hero, 1);
                var far = Rat(hero, 2);
                AimWest(game, "Wand_Fire");
                Assert.AreEqual(hp, hero.HPCur);
                Assert.Less(near.HPCur, 100);
                Assert.Less(far.HPCur, 100);
            }
        }

        [Test]
        public void FireWand_BurnsFirstTreeAndStopsBeforeRat()
        {
            for (int distance = 2; distance >= 1; distance--) {
                using (new SeededEngine(69))
                using (var game = Start()) {
                    var hero = game.Player;
                    var tree = hero.CurrentField.GetTile(hero.PosX - distance, hero.PosY);
                    tree.Foreground = PlaceID.pid_Tree;
                    var behind = Rat(hero, distance + 1);
                    AimWest(game, "Wand_Fire");
                    Assert.AreEqual(PlaceID.pid_Undefined, tree.ForeBase, "Tree at distance " + distance);
                    Assert.AreEqual(100, behind.HPCur);
                }
            }
        }

        [Test]
        public void GrapplingHook_PullsOneTileOrHitsTheBlockingCreature()
        {
            using (new SeededEngine(69))
            using (var game = Start()) {
                var hero = game.Player;
                int x = hero.PosX, y = hero.PosY;
                var field = hero.CurrentField;
                AimWest(game, "GrapplingHook");
                Assert.AreEqual(x - 1, hero.PosX);
                Assert.AreSame(hero, field.FindCreature(x - 1, y));
                Assert.IsNull(field.FindCreature(x, y));
            }
            using (new SeededEngine(69))
            using (var game = Start()) {
                var hero = game.Player;
                var origin = hero.Location;
                var near = Rat(hero, 1);
                AimWest(game, "GrapplingHook");
                Assert.AreEqual(origin, hero.Location);
                Assert.Less(near.HPCur, 100);
            }
        }

        [Test]
        public void GrapplingHook_LeavesNonSwimmerInPitAtWaterButPullsOntoRubble()
        {
            foreach (int ground in new[] { PlaceID.pid_Water, PlaceID.pid_Rubble }) {
                using (new SeededEngine(69))
                using (var game = Start()) {
                    var hero = game.Player;
                    var field = hero.CurrentField;
                    int x = hero.PosX, y = hero.PosY;
                    field.GetTile(x - 1, y).Background = (ushort)ground;
                    Assert.IsFalse(hero.CanMove(field, x - 1, y));
                    TestWorld.ApplyEffect(hero, EffectID.eid_PitTrap);
                    Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_PitTrap));
                    AimWest(game, "GrapplingHook");
                    bool pulled = ground == PlaceID.pid_Rubble;
                    Assert.AreEqual(pulled ? x - 1 : x, hero.PosX);
                    Assert.AreSame(hero, field.FindCreature(hero.PosX, y));
                    Assert.AreEqual(pulled, hero.Effects.FindEffectByID(EffectID.eid_PitTrap) == null);
                }
            }
        }

        [Test]
        public void Polymorph_AimingAtPlayerTileSpendsOneChargeAndCanReload()
        {
            const int slot = SaveLoadScenarios.TestSlot;
            PlayerSnapshot after;
            int turn, experience;
            using (new SeededEngine(48))
            using (var game = Start()) {
                var hero = game.Player;
                var wand = TestWorld.SpawnItem(hero, "Wand_Polymorph", 1, true);
                wand.State = ItemState.is_Normal;
                wand.Bonus = 2;
                turn = hero.Turn;
                experience = hero.Experience;
                var host = (TestHost)GlobalVars.nwrHost;

                game.DoPlayerAction(CreatureAction.caItemUse, wand.UID);
                Assert.IsNotNull(host.PendingTarget);
                Assert.AreSame(wand, host.PendingTarget.Source);
                Assert.AreEqual(EffectID.eid_Polymorph, host.PendingTarget.EffID);
                Assert.AreEqual(1, wand.Bonus);
                Assert.AreEqual(turn, hero.Turn);
                // Use the map click handler's direction calculation for the caster's tile.
                int direction = Directions.GetDirByCoords(hero.PosX, hero.PosY, hero.PosX, hero.PosY);
                Assert.AreEqual(Directions.DtPlace, direction);
                host.AnswerDirection(direction);
                Assert.IsNull(host.PendingTarget);
                game.ProcessGameStep();

                Assert.AreEqual(1, wand.Bonus);
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.AreEqual(experience, hero.Experience);
                Assert.AreSame(hero, hero.CurrentField.FindCreature(hero.PosX, hero.PosY));
                after = PlayerSnapshot.Capture(hero);
                game.SaveGame(slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                after.AssertMatches(PlayerSnapshot.Capture(hero), "self-directed Polymorph");
                var wand = hero.FindItem("Wand_Polymorph");
                Assert.IsNotNull(wand);
                Assert.AreEqual(1, wand.Bonus);
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.AreEqual(experience, hero.Experience);
                Assert.AreSame(hero, hero.CurrentField.FindCreature(hero.PosX, hero.PosY));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void Polymorph_AtFieldEdgeCannotCreateCreatureOnWrongMap()
        {
            using (new SeededEngine(69))
            using (var game = Start()) {
                var hero = game.Player;
                var village = hero.CurrentField;
                int y = hero.PosY;
                Assert.IsNull(village.FindCreature(0, y));
                village.GetTile(0, y).Background = PlaceID.pid_Floor;
                village.GetTile(0, y).Foreground = PlaceID.pid_Undefined;
                hero.TransferTo(hero.LayerID, 2, 2, 0, y, StaticData.MapArea, true, false);
                var west = game.GetField(hero.LayerID, 1, 2);
                var tree = west.GetTile(west.Width - 1, y);
                tree.Foreground = PlaceID.pid_Tree;
                Assert.AreSame(tree, village.GetTile(-1, y));
                int before = village.Creatures.Count;
                AimWest(game, "Wand_Polymorph");
                Assert.AreEqual(before, village.Creatures.Count);
                Assert.AreEqual(PlaceID.pid_Tree, tree.ForeBase);
            }
        }

        // FOE-03. Step() moves the temporary map object before checking the
        // barrier or the victim. Record visible tiles independently of HP.
        private static void CheckPath(NWCreature caster, Action attack, params ExtPoint[] expected)
        {
            var host = (TestHost)GlobalVars.nwrHost;
            var features = caster.CurrentField.Features;
            int before = features.Count;
            var path = new List<ExtPoint>();
            var frames = new List<int>();
            host.OnRepaint = () => {
                if (features.Count > before) {
                    var ray = features[before] as MapObject;
                    if (ray == null) return;
                    path.Add(new ExtPoint(ray.PosX, ray.PosY));
                    if (ray.AnimKind == AnimationKind.Direction)
                        frames.Add(ray.ImageIndex - ray.ImagesOrigin + 1);
                }
            };
            try {
                attack();
            } finally {
                host.OnRepaint = null;
            }
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            Assert.AreEqual(before, features.Count, "temporary ray left on field");
            CollectionAssert.AreEqual(expected, path, caster.Entry.Sign);
            // The staged lane runs east, including shots at the adjacent rat.
            foreach (int frame in frames) Assert.AreEqual(Directions.DtEast, frame, caster.Entry.Sign);
            if (caster.Entry.Sign == "Wyvern") Assert.AreEqual(expected.Length, frames.Count);
        }

        private static void Breathe(NWCreature dragon, SkillID skill, NWCreature target, params ExtPoint[] path)
        {
            using (var ext = new EffectExt()) {
                ext.SetParam(EffectParams.ep_Creature, target);
                CheckPath(dragon, () => dragon.UseSkill(skill, ext), path);
            }
        }

        private static void CheckBreath(string sign, SkillID skill, AbilityID resistance)
        {
            using (new SeededEngine(69))
            using (var game = Start()) {
                var hero = game.Player;
                var field = hero.CurrentField;
                var dragon = field.AddCreature(hero.PosX - 4, hero.PosY, game.FindDataEntry(sign).GUID);
                Assert.Greater(dragon.GetSkill(skill), 0, sign);
                var near = Rat(hero, 3);
                var far = Rat(hero, 1);
                var middle = new ExtPoint(hero.PosX - 2, hero.PosY);
                var tile = field.GetTile(middle.X, middle.Y);

                // The opposite element must not protect this target.
                var opposite = resistance == AbilityID.Resist_Heat ? AbilityID.Resist_Cold : AbilityID.Resist_Heat;
                near.SetAbility(opposite, 1);
                Breathe(dragon, skill, near, near.Location);
                Assert.Less(near.HPCur, 100, sign);
                Assert.AreEqual(100, far.HPCur, sign);

                near.HPCur = 100;
                near.SetAbility(opposite, 0);
                near.SetAbility(resistance, 1);
                Breathe(dragon, skill, near, near.Location);
                Assert.AreEqual(100, near.HPCur, sign);

                tile.Foreground = PlaceID.pid_Tree;
                Breathe(dragon, skill, far, near.Location, middle);
                Assert.AreEqual(PlaceID.pid_Tree, tile.ForeBase, sign);
                Assert.AreEqual(100, far.HPCur, sign);

                tile.Foreground = PlaceID.pid_Undefined;
                var shielded = Rat(hero, 2);
                shielded.SetAbility(AbilityID.Resist_Ray, 1);
                Breathe(dragon, skill, far, near.Location, middle, far.Location);
                Assert.AreEqual(100, near.HPCur, sign);
                Assert.AreEqual(100, shielded.HPCur, sign);
                Assert.Less(far.HPCur, 100, sign);
            }
        }

        [Test]
        public void DragonBreath_StopsAtTreesAndPassesThroughResistantCreatures()
        {
            CheckBreath("FireDragon", SkillID.Sk_Firedragon_Breath, AbilityID.Resist_Heat);
            CheckBreath("IceDragon", SkillID.Sk_Icedragon_Breath, AbilityID.Resist_Cold);
            CheckBreath("Wyvern", SkillID.Sk_Wyvern_Breath, AbilityID.Resist_Heat);
            CheckBreath("Scyld", SkillID.Sk_Scyld_Breath, AbilityID.Resist_Cold);
        }

        [Test]
        public void ScyldRay_DealsFiniteDamageAndRetracesThroughAnInterveningRat()
        {
            using (new SeededEngine(74))
            using (var game = Start()) {
                var hero = game.Player;
                var field = hero.CurrentField;
                var scyld = field.AddCreature(hero.PosX - 4, hero.PosY, GlobalVars.cid_Scyld);
                var near = Rat(hero, 3);
                var middle = Rat(hero, 2);
                var far = Rat(hero, 1);
                near.HPMax = near.HPCur = far.HPMax = far.HPCur = 500;
                near.SetAbility(AbilityID.Resist_DeathRay, 1);
                middle.SetAbility(AbilityID.Resist_Ray, 1);
                var skill = SkillID.Sk_Scyld_Ray;
                Assert.Greater(scyld.GetSkill(skill), 0);
                Breathe(scyld, skill, far, near.Location, middle.Location, far.Location);
                Assert.AreEqual(500, near.HPCur);
                Assert.AreEqual(100, middle.HPCur);
                Assert.That(500 - far.HPCur, Is.InRange(26, 125));
                int after = far.HPCur;
                middle.HPCur = 40;
                middle.SetAbility(AbilityID.Ab_RayAbsorb, 1);
                Breathe(scyld, skill, far, near.Location, middle.Location);
                Assert.AreEqual(50, middle.HPCur);
                Assert.AreEqual(after, far.HPCur);

                int casterHP = scyld.HPCur;
                near.SetAbility(AbilityID.Resist_DeathRay, 0);
                middle.SetAbility(AbilityID.Ab_RayReflect, 1);
                var rec = EffectsData.dbEffects[(int)EffectID.eid_Scyld_Ray];
                var saved = rec.Magnitude;
                try {
                    rec.Magnitude = new MNXRange(3, 3);
                    Breathe(scyld, skill, far, near.Location, middle.Location, near.Location, scyld.Location);
                } finally {
                    rec.Magnitude = saved;
                }
                Assert.AreEqual(50, middle.HPCur);
                Assert.AreEqual(after, far.HPCur);
                Assert.AreEqual(casterHP, scyld.HPCur, "Scyld resists the return");
                Assert.That(500 - near.HPCur, Is.InRange(52, 250));
            }
        }

        [Test]
        public void ScyldRay_OnlyAwardsTheReflectorForAReturnKill()
        {
            foreach (bool surviveOutbound in new[] { false, true }) {
                using var seed = new SeededEngine(74);
                using var game = Start();
                var hero = game.Player;
                var scyld = hero.CurrentField.AddCreature(hero.PosX - 2, hero.PosY, GlobalVars.cid_Scyld);
                var rat = Rat(hero, 1);
                rat.HPCur = 1;
                rat.LastAttacker = hero;
                if (surviveOutbound)
                    rat.AddEffect(EffectID.eid_Immortal, ItemState.is_Normal, EffectAction.ea_Persistent, 10, "");
                hero.SetAbility(AbilityID.Ab_RayReflect, 1);
                int xp = hero.Experience, casterXP = scyld.Experience;
                int reward = surviveOutbound ? hero.GetAttackExp(rat) : 0;
                var rec = EffectsData.dbEffects[(int)EffectID.eid_Scyld_Ray];
                var saved = rec.Magnitude;
                try {
                    rec.Magnitude = new MNXRange(3, 3);
                    Breathe(scyld, SkillID.Sk_Scyld_Ray, hero, rat.Location, hero.Location, rat.Location, scyld.Location);
                } finally {
                    rec.Magnitude = saved;
                }
                Assert.AreEqual(CreatureState.Dead, rat.State);
                Assert.AreSame(surviveOutbound ? hero : scyld, rat.LastAttacker);
                Assert.AreEqual(xp + reward, hero.Experience);
                Assert.AreEqual(casterXP, scyld.Experience);
            }
        }

        [Test]
        public void ElleGiant_FatalBoulderNamesThrowerOnlyAfterSecondLifeIsSpent()
        {
            using var seed = new SeededEngine(74);
            using var game = Start();
            var hero = game.Player;
            var giant = hero.CurrentField.AddCreature(hero.PosX - 1, hero.PosY, game.FindDataEntry("ElleGiant").GUID);
            var previous = game.FindCreature(GlobalVars.cid_Hela);
            Assert.IsNotNull(previous);
            hero.LastAttacker = previous;
            hero.HPCur = 1;
            hero.AddEffect(EffectID.eid_Immortal, ItemState.is_Normal, EffectAction.ea_Persistent, 10, "");
            var reason = BaseLocale.Format(RS.rs_Rsn_KilledByEnemy, new object[] {
                giant.GetDeclinableName(Number.nSingle, Case.cInstrumental) });
            var messages = ((TestHost)GlobalVars.nwrHost).Messages;
            Breathe(giant, SkillID.Sk_Ellegiant_Throw, hero, hero.Location);
            Assert.AreEqual(CreatureState.Alive, hero.State);
            Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Immortal));
            Assert.AreSame(previous, hero.LastAttacker);
            CollectionAssert.DoesNotContain(messages, reason);

            Breathe(giant, SkillID.Sk_Ellegiant_Throw, hero, hero.Location);
            Assert.AreEqual(CreatureState.Dead, hero.State);
            Assert.AreSame(giant, hero.LastAttacker);
            CollectionAssert.Contains(messages, reason);
        }

        [Test]
        public void WyvernBreath_OnlyAttributesTheFatalHitToTheCaster()
        {
            using var seed = new SeededEngine(69);
            using var game = Start();
            var hero = game.Player;
            var wyvern = hero.CurrentField.AddCreature(hero.PosX - 3, hero.PosY, game.FindDataEntry("Wyvern").GUID);
            var near = Rat(hero, 2);
            var far = Rat(hero, 1);
            near.LastAttacker = far.LastAttacker = hero;
            far.HPCur = 1;
            int xp = wyvern.Experience;
            Breathe(wyvern, SkillID.Sk_Wyvern_Breath, far, near.Location, far.Location);
            Assert.Less(near.HPCur, 100);
            Assert.AreSame(hero, near.LastAttacker);
            Assert.AreEqual(CreatureState.Dead, far.State);
            Assert.AreSame(wyvern, far.LastAttacker);
            Assert.AreEqual(xp, wyvern.Experience);
        }

        [Test]
        public void ElleGiant_BoulderStopsAtFirstCreatureDespiteRayDefenses()
        {
            using (new SeededEngine(74))
            using (var game = Start()) {
                var hero = game.Player;
                var field = hero.CurrentField;
                var giant = field.AddCreature(hero.PosX - 4, hero.PosY, game.FindDataEntry("ElleGiant").GUID);
                var near = Rat(hero, 3);
                var far = Rat(hero, 1);
                near.SetAbility(AbilityID.Ab_RayReflect, 1);
                near.SetAbility(AbilityID.Ab_RayAbsorb, 1);
                near.SetAbility(AbilityID.Resist_Ray, 1);
                int before = field.Items.Count;
                Breathe(giant, SkillID.Sk_Ellegiant_Throw, far, near.Location);
                Assert.That(100 - near.HPCur, Is.InRange(51, 62));
                Assert.AreEqual(100, far.HPCur);
                Assert.AreEqual(before + 1, field.Items.Count);
                var boulder = field.Items[before];
                Assert.AreEqual("Boulder", boulder.Entry.Sign);
                Assert.AreEqual(near.Location, boulder.Location);
            }
        }

        [Test]
        public void Slinn_GoutPoisonResistanceStopsDamageButLuckFallsAlongTheLane()
        {
            using (new SeededEngine(74))
            using (var game = Start()) {
                var hero = game.Player;
                var field = hero.CurrentField;
                var slinn = field.AddCreature(hero.PosX - 4, hero.PosY, game.FindDataEntry("Slinn").GUID);
                var near = Rat(hero, 3);
                var far = Rat(hero, 1);
                near.Luck = far.Luck = 5;
                near.SetAbility(AbilityID.Resist_Poison, 1);
                far.SetAbility(AbilityID.Resist_Ray, 1);
                var middle = new ExtPoint(hero.PosX - 2, hero.PosY);
                Breathe(slinn, SkillID.Sk_Slinn_Gout, far, near.Location, middle, far.Location);
                Assert.AreEqual(100, near.HPCur);
                Assert.That(100 - far.HPCur, Is.InRange(6, 25));
                Assert.AreEqual(4, near.Luck);
                Assert.AreEqual(4, far.Luck);
                field.GetTile(middle.X, middle.Y).Foreground = PlaceID.pid_Tree;
                int hp = far.HPCur;
                Breathe(slinn, SkillID.Sk_Slinn_Gout, far, near.Location, middle);
                Assert.AreEqual(hp, far.HPCur);
                Assert.AreEqual(3, near.Luck);
                Assert.AreEqual(4, far.Luck);
            }
        }

        [Test]
        public void WyvernBrain_BreathHitsAdjacentCreatureAndRejectsForeignCoordinates()
        {
            using (new SeededEngine(69))
            using (var game = Start()) {
                var hero = game.Player;
                var wyvern = hero.CurrentField.AddCreature(hero.PosX - 2, hero.PosY, game.FindDataEntry("Wyvern").GUID);
                var local = Rat(hero, 1);
                var west = game.GetField(hero.LayerID, hero.Field.X - 1, hero.Field.Y);
                Assert.IsNull(west.FindCreature(local.PosX, local.PosY));
                var remote = west.AddCreature(local.PosX, local.PosY, local.CLSID);
                Assert.AreSame(west, remote.CurrentField);
                Assert.AreEqual(local.Location, remote.Location);
                remote.HPMax = remote.HPCur = 100;

                // Wyvern breath outranks the maximum melee roll. Restrict the
                // brain to ranged attacks so a melee hit cannot pass this test.
                CheckPath(wyvern, () => wyvern.Brain.Attack(remote, true));
                Assert.AreEqual(100, local.HPCur);
                Assert.AreEqual(100, remote.HPCur);
                CheckPath(wyvern, () => wyvern.Brain.Attack(local, true), local.Location);
                Assert.Less(local.HPCur, 100);
                Assert.AreEqual(100, remote.HPCur);
            }
        }

        [Test]
        public void MonsterBreath_ReachesAdjacentCreatureTarget()
        {
            using (new SeededEngine(69))
            using (var game = Start())
            using (var ext = new EffectExt()) {
                var hero = game.Player;
                var near = Rat(hero, 1);
                var beyond = Rat(hero, 2);
                ext.SetParam(EffectParams.ep_Creature, near);
                hero.UseEffect(EffectID.eid_Wyvern_Breath, null, InvokeMode.im_Use, ext);
                Assert.Less(near.HPCur, 100);
                Assert.AreEqual(100, beyond.HPCur);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
