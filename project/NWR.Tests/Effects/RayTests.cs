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

        // ITEM-12, #122. Inventory use requests a direction. It is distinct from
        // throwing a wielded gem, which currently fails in the impact callback.
        [Test]
        public void BlackGem_DirectedUseChecksLooseRingAndCanExceedMaxHP()
        {
            foreach (string position in new[] { "worn", "loose", "bagged", "dropped" })
            foreach (int hp in new[] { 5, 500 })
            using (new SeededEngine(59))
            using (var game = Start()) {
                var hero = game.Player;
                var ring = hero.FindItem("Ring_SoulTrapping");
                Assert.AreEqual(0, ring.Bonus);
                if (ring.InUse) hero.RemoveItem(ring);
                if (position == "worn") hero.WearItem(ring);
                if (position == "dropped") hero.DropItem(ring);
                if (position == "bagged")
                    Assert.IsTrue(hero.PutInBag(TestWorld.SpawnItem(hero, "RedBag", 1, true), ring));
                Assert.AreEqual(position == "worn", ring.InUse);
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
                Assert.AreEqual(10 + (carried ? 0 : drained), hero.HPCur);
                Assert.AreEqual(max, hero.HPMax_Renamed);
                Assert.AreEqual(xp, hero.Experience);
                Assert.AreEqual(0, ring.Bonus);
                Assert.IsNotNull(hero.FindItem("BlackGem"));
                Console.WriteLine("Directed gem {0} vs {1}, drained {2}, hero {3}/{4}",
                    position, hp, drained, hero.HPCur, max);
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, hero.Turn);
                int after = hero.HPCur;
                if (!killed && !carried) Assert.Greater(after, max);
                game.SaveGame(SaveLoadScenarios.TestSlot);
                game.LoadGame(SaveLoadScenarios.TestSlot);
                hero = game.Player;
                Assert.AreEqual(after, hero.HPCur);
                Assert.AreEqual(max, hero.HPMax_Renamed);
                Assert.AreEqual(1, hero.FindItem("BlackGem").Count);
                int id = GlobalVars.iid_SoulTrapping_Ring;
                if (carried) ring = hero.FindItem("Ring_SoulTrapping");
                else if (position == "bagged") ring = (Item)hero.FindItem("RedBag").Contents.FindByCLSID(id);
                else ring = (Item)hero.CurrentField.Items.FindByCLSID(id);
                Assert.AreEqual(position == "worn", ring.InUse);
                Assert.AreEqual(0, ring.Bonus);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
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
                        Assert.That(ratHP - behind.HPCur, Is.InRange(6, 21));
                    }
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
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
