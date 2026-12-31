using System;
using System.Collections.Generic;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Universe;
using ZRLib.Core;

namespace NWR.Tests.Integration
{
    // The driver knows the map. Movement, waiting and melee use the normal action loop.
    internal static class FieldPlay
    {
        internal static readonly int[] Order = {
            Directions.DtEast, Directions.DtSouthEast, Directions.DtNorthEast, Directions.DtSouth,
            Directions.DtSouthWest, Directions.DtNorthWest, Directions.DtNorth, Directions.DtWest
        };

        private static int NextStep(Player hero, List<NWCreature> targets, out NWCreature nearest, bool avoidTraps = false, bool allowOccupied = false)
        {
            int index;
            int step = Search(hero, Order, allowOccupied, (x, y) => {
                for (int i = 0; i < targets.Count; i++) {
                    if (Math.Abs(targets[i].PosX - x) <= 1 && Math.Abs(targets[i].PosY - y) <= 1)
                        return i;
                }
                return -1;
            }, out index, avoidTraps, allowWait: true);
            nearest = step == Directions.DtNone ? null : targets[index];
            return step;
        }

        private static readonly int[] NorthFirst = {
            Directions.DtNorth, Directions.DtEast, Directions.DtNorthEast, Directions.DtSouthEast,
            Directions.DtSouth, Directions.DtWest, Directions.DtSouthWest, Directions.DtNorthWest
        };

        // Occupied tiles are valid here. A movement command may spend the turn in melee.
        public static int StepToPit(Player hero)
        {
            int unused;
            return Search(hero, NorthFirst, true, (x, y) =>
                hero.CurrentField.GetTile(x, y).ForeBase == PlaceID.pid_SmallPit ? 0 : -1, out unused);
        }

        private static int Search(Player hero, int[] order, bool allowCombat,
            Func<int, int, int> rank, out int best, bool avoidTraps = false, bool allowWait = false)
        {
            var field = hero.CurrentField;
            int step = Search(hero.Location, StaticData.FieldWidth, StaticData.FieldHeight, order,
                (x, y) => (allowCombat || field.FindCreature(x, y) == null) &&
                    (!avoidTraps || !field.IsTrap(x, y)) && hero.CanMove(field, x, y),
                rank, out best);
            if (!allowWait && step == Directions.DtNone)
                throw new InvalidOperationException("No reachable target on turn " + hero.Turn);
            return step;
        }

        // Search one distance at a time. Rank breaks ties, with -1 for non-goal tiles.
        // Recompute after each turn because opponents and destinations can move.
        internal static int Search(BSLib.ExtPoint start, int width, int height, int[] order,
            Func<int, int, bool> passable, Func<int, int, int> rank, out int best)
        {
            return Search(start, width, height, order, (fromX, fromY, x, y) => passable(x, y), rank, out best);
        }

        internal static int Search(BSLib.ExtPoint start, int width, int height, int[] order,
            Func<int, int, int, int, bool> canStep, Func<int, int, int> rank, out int best)
        {
            var queue = new Queue<int>();
            var first = new int[width, height];
            queue.Enqueue(start.Y * width + start.X);
            first[start.X, start.Y] = Directions.DtPlace;
            best = int.MaxValue;
            while (queue.Count > 0) {
                int step = Directions.DtNone;
                for (int count = queue.Count; count > 0; count--) {
                    int cell = queue.Dequeue(), x = cell % width, y = cell / width;
                    int candidate = rank(x, y);
                    if (candidate >= 0 && candidate < best) {
                        best = candidate;
                        step = first[x, y];
                        if (best == 0) return step;
                    }
                    if (step != Directions.DtNone) continue;
                    foreach (int dir in order) {
                        int nx = x + Directions.Data[dir].DX, ny = y + Directions.Data[dir].DY;
                        if (nx < 0 || nx >= width || ny < 0 || ny >= height || first[nx, ny] != 0) continue;
                        if (!canStep(x, y, nx, ny)) continue;
                        first[nx, ny] = first[x, y] == Directions.DtPlace ? dir : first[x, y];
                        queue.Enqueue(ny * width + nx);
                    }
                }
                if (step != Directions.DtNone) return step;
            }
            return Directions.DtNone;
        }

        // Use layer coordinates to plan across field edges, but check each tile on
        // its own field just as MoveTo does. The driver knows even undiscovered traps.
        public static int ForestStep(Player hero, NWCreature elder, bool askPassage)
        {
            var layer = hero.CurrentField.Layer;
            var start = hero.CurrentField.GetLayerTileCoords(hero.Location);
            var goal = elder.CurrentField.GetLayerTileCoords(elder.Location);
            int unused;
            return Search(start, layer.Width, layer.Height, Order, (x, y) => {
                var field = layer.GetField(x / StaticData.FieldWidth, y / StaticData.FieldHeight);
                if (field.LandID != GlobalVars.Land_Forest && field.LandID != GlobalVars.Land_Village) return false;
                int tx = x % StaticData.FieldWidth, ty = y % StaticData.FieldHeight;
                bool canYield = askPassage && field == hero.CurrentField && field.LandID == GlobalVars.Land_Village;
                return (canYield || field.FindCreature(tx, ty) == null) && !field.IsTrap(tx, ty) && hero.CanMove(field, tx, ty);
            }, (x, y) => Math.Abs(goal.X - x) <= 1 && Math.Abs(goal.Y - y) <= 1 &&
                x / StaticData.FieldWidth == elder.Field.X && y / StaticData.FieldHeight == elder.Field.Y ? 0 : -1,
                out unused);
        }

        public static void CrossToHalls(NWGameSpace game)
        {
            int start = game.Player.Turn;
            CrossDisks(game, Order, tile => tile == PlaceID.pid_cr_w || tile == PlaceID.pid_cr_wl);
            Assert.AreSame(game.GetField(GlobalVars.Layer_GrynrHalls, 0, 0), game.Player.CurrentField);
            Console.WriteLine("Crossed to Grynr Halls in {0} turns, arrived on turn {1}",
                game.Player.Turn - start, game.Player.Turn);
        }

        // Disks disappear on departure. An uncovered tile selects a destination by color.
        internal static void CrossDisks(NWGameSpace game, int[] order, Func<int, bool> exitColor)
        {
            var hero = game.Player;
            var field = hero.CurrentField;
            Assert.AreEqual(GlobalVars.Land_Crossroads, field.LandID);
            int start = hero.Turn;
            while (hero.CurrentField == field) {
                RequireControl(game);
                Assert.Less(hero.Turn - start, 100, "Crossroads");
                var disk = field.GetTile(hero.PosX, hero.PosY);
                Assert.AreEqual(PlaceID.pid_cr_Disk_Pressed, disk.ForeBase);
                int unused;
                int dir = Search(hero.Location, StaticData.FieldWidth, StaticData.FieldHeight, order,
                    (x, y) => {
                        var tile = field.GetTile(x, y);
                        return (tile.ForeBase == PlaceID.pid_cr_Disk || exitColor(tile.BackBase)) && hero.CanMove(field, x, y);
                    }, (x, y) => {
                        var tile = field.GetTile(x, y);
                        if (tile.ForeBase == PlaceID.pid_cr_Disk || tile.ForeBase == PlaceID.pid_cr_Disk_Pressed)
                            return -1;
                        return exitColor(tile.BackBase) ? 0 : -1;
                    }, out unused);
                Assert.AreNotEqual(Directions.DtNone, dir, "No route across the disks");
                int turn = hero.Turn;
                game.DoPlayerAction(CreatureAction.caMove, dir);
                game.ProcessGameStep();
                RequireSurvival(hero, turn);
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.AreEqual(PlaceID.pid_Undefined, disk.ForeBase);
            }
        }

        public static void WalkToVortex(NWGameSpace game)
        {
            var hero = game.Player;
            var layer = hero.CurrentField.Layer;
            var field = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
            var vortex = field.FindGate(74, 3);
            Assert.IsNotNull(vortex);
            Assert.AreEqual(PlaceID.pid_Vortex, field.GetTile(74, 3).ForeBase);
            var goal = field.GetLayerTileCoords(vortex.Location);
            var moves = hero.Movements;
            int start = hero.Turn;
            int width = StaticData.FieldWidth, height = StaticData.FieldHeight;
            while (hero.CurrentField != layer.GetField(5, 7)) {
                RequireControl(game);
                Assert.Less(hero.Turn - start, 270, "Journey to Slaeter Sea");
                Assert.AreSame(layer, hero.CurrentField.Layer);
                int unused;
                var here = hero.CurrentField.GetLayerTileCoords(hero.Location);
                int dir = Search(here, layer.Width, layer.Height, Order, (x, y) => {
                    if (x / width < 2 || x / width > 4 || y / height < 2 || y / height > 4) return false;
                    var next = layer.GetField(x / width, y / height);
                    int tx = x % width, ty = y % height;
                    int fore = next.GetTile(tx, ty).ForeBase;
                    if (x == goal.X && y == goal.Y) return true;
                    return fore != PlaceID.pid_Vortex && fore != PlaceID.pid_VortexStrange &&
                        !next.IsTrap(tx, ty) && next.FindCreature(tx, ty) == null && next.IsValidMove(tx, ty, moves);
                }, (x, y) => x == goal.X && y == goal.Y ? 0 : -1, out unused);
                Assert.AreNotEqual(Directions.DtNone, dir, "No path to the vortex");
                int turn = hero.Turn;
                // Stop time one step before entering the vortex so the Norseman
                // cannot take the ship while the Viking crosses the water.
                if (Math.Abs(here.X - goal.X) <= 1 && Math.Abs(here.Y - goal.Y) <= 1 && !game.TimeStop) {
                    var scroll = hero.FindItem("Scroll_TimeStop");
                    Assert.IsNotNull(scroll);
                    game.DoPlayerAction(CreatureAction.caItemUse, scroll.UID);
                } else game.DoPlayerAction(CreatureAction.caMove, dir);
                game.ProcessGameStep();
                RequireSurvival(hero, turn);
                Assert.AreEqual(turn + 1, hero.Turn);
            }
            Assert.IsTrue(game.TimeStop);
            Assert.IsNull(hero.FindItem("Scroll_TimeStop"));
            Assert.AreEqual(vortex.TargetPos, hero.Location);
            Console.WriteLine("Walked through vortex in {0} turns, HP {1}", hero.Turn - start, hero.HPCur);
        }

        // The ship and Mimer's Well are in the same column of Midgard fields.
        // Follow the land route north, avoiding vortices, traps and moving actors.
        public static void WalkToWell(NWGameSpace game)
        {
            var hero = game.Player;
            var layer = hero.CurrentField.Layer;
            var realm = game.GetField(GlobalVars.Layer_Midgard, 5, 2);
            var gate = game.MimerWellEntrance;
            Assert.AreSame(game.GetField(GlobalVars.Layer_Midgard, 5, 7), hero.CurrentField);
            int start = hero.Turn;
            int width = StaticData.FieldWidth, height = StaticData.FieldHeight;
            while (hero.CurrentField != realm || !hero.Location.Equals(gate.Location)) {
                RequireControl(game);
                Assert.Less(hero.Turn - start, 120, "Journey to Mimer's Well");
                Assert.AreSame(layer, hero.CurrentField.Layer);
                Assert.AreEqual(5, hero.Field.X);
                int unused;
                var here = new BSLib.ExtPoint(hero.PosX, hero.Field.Y * height + hero.PosY);
                int dir = Search(here, width, layer.Height, NorthFirst, (x, y) => {
                    var field = layer.GetField(5, y / height);
                    int ty = y % height;
                    int fore = field.GetTile(x, ty).ForeBase;
                    return fore != PlaceID.pid_Vortex && fore != PlaceID.pid_VortexStrange &&
                        !field.IsTrap(x, ty) && field.FindCreature(x, ty) == null && hero.CanMove(field, x, ty);
                }, (x, y) => x == gate.PosX && y == 2 * height + gate.PosY ? 0 : -1, out unused);
                Assert.AreNotEqual(Directions.DtNone, dir, "No path to the well");
                int turn = hero.Turn;
                game.DoPlayerAction(CreatureAction.caMove, dir);
                game.ProcessGameStep();
                RequireSurvival(hero, turn);
                Assert.AreEqual(turn + 1, hero.Turn);
            }
            Console.WriteLine("Walked to Mimer's Well in {0} turns, HP {1}", hero.Turn - start, hero.HPCur);
        }

        // Cache a long route across Midgard. Once on Bifrost, follow the
        // moving god even when the closest reachable tile is out of range.
        private static Stack<int> BridgePath(Player hero, NWCreature god, HashSet<int> blocked)
        {
            var layer = hero.CurrentField.Layer;
            var here = hero.CurrentField.GetLayerTileCoords(hero.Location);
            var goal = god.CurrentField.GetLayerTileCoords(god.Location);
            int width = layer.Width, height = layer.Height;
            int w = StaticData.FieldWidth, h = StaticData.FieldHeight;
            int start = here.Y * width + here.X;
            var incoming = new int[width * height];
            var queue = new Queue<int>();
            incoming[start] = Directions.DtPlace;
            queue.Enqueue(start);
            // Model a launch on water without changing the hero's abilities.
            var walking = hero.Movements;
            walking.Exclude(Movements.mkSwim);
            var sailing = hero.Movements;
            sailing.Include(Movements.mkSwim);
            int nearest = start, best = int.MaxValue;
            while (queue.Count > 0) {
                int cell = queue.Dequeue(), x = cell % width, y = cell / width;
                int distance = Math.Max(Math.Abs(goal.X - x), Math.Abs(goal.Y - y));
                if (distance < best) {
                    best = distance;
                    nearest = cell;
                    if (best <= 1) break;
                }
                for (int dir = Directions.DtFlatFirst; dir <= Directions.DtFlatLast; dir++) {
                    int nx = x + Directions.Data[dir].DX, ny = y + Directions.Data[dir].DY;
                    if (nx < 0 || nx >= width || ny < 0 || ny >= height) continue;
                    int next = ny * width + nx;
                    if (incoming[next] != 0 || blocked.Contains(next)) continue;
                    var field = layer.GetField(nx / w, ny / h);
                    if (hero.CurrentField == god.CurrentField && field != god.CurrentField) continue;
                    int tx = nx % w, ty = ny % h;
                    // The northern edge collapses the bridge and enters Asgard.
                    if (field.LandID == GlobalVars.Land_Bifrost && ty == 0) continue;
                    var tile = field.GetTile(tx, ty);
                    if (tile.BackBase == PlaceID.pid_Space || tile.ForeBase == PlaceID.pid_Vortex ||
                        tile.ForeBase == PlaceID.pid_VortexStrange || field.IsTrap(tx, ty) ||
                        field.FindCreature(tx, ty) != null) continue;
                    var moves = tile.BackBase == PlaceID.pid_Water ? sailing : walking;
                    if (!field.IsValidMove(tx, ty, moves)) continue;
                    incoming[next] = dir;
                    queue.Enqueue(next);
                }
            }
            var path = new Stack<int>();
            for (int cell = nearest; cell != start;) {
                int dir = incoming[cell];
                path.Push(dir);
                cell -= Directions.Data[dir].DY * width + Directions.Data[dir].DX;
            }
            return path;
        }

        public static void ReachHeimdall(NWGameSpace game, NWCreature god)
        {
            var hero = game.Player;
            var layer = hero.CurrentField.Layer;
            var bridge = god.CurrentField;
            var blocked = new HashSet<int>();
            var path = new Stack<int>();
            int start = hero.Turn, launches = 0;
            for (int i = 0; i < 500 && !game.IsRagnarok; i++) {
                RequireControl(game);
                Assert.AreEqual(CreatureState.Alive, god.State);
                Assert.AreSame(bridge, god.CurrentField);
                Assert.AreSame(layer, hero.CurrentField.Layer);
                if (path.Count == 0 || hero.CurrentField == bridge)
                    path = BridgePath(hero, god, blocked);
                int turn = hero.Turn;
                if (path.Count == 0) {
                    Assert.AreSame(bridge, hero.CurrentField, "No path to Bifrost");
                    game.DoPlayerAction(CreatureAction.caWait, 0);
                    game.ProcessGameStep();
                } else {
                    var here = hero.CurrentField.GetLayerTileCoords(hero.Location);
                    int dir = path.Pop();
                    int x = here.X + Directions.Data[dir].DX, y = here.Y + Directions.Data[dir].DY;
                    var field = layer.GetField(x / StaticData.FieldWidth, y / StaticData.FieldHeight);
                    int tx = x % StaticData.FieldWidth, ty = y % StaticData.FieldHeight;
                    if (!hero.Sail && field.GetTile(tx, ty).BackBase == PlaceID.pid_Water) {
                        // Choose a clear launch site within the current field.
                        if (field != hero.CurrentField || field.FindCreature(tx, ty) != null) {
                            blocked.Add(y * layer.Width + x);
                            path.Clear();
                            continue;
                        }
                        TravelTests.LaunchShip(game, dir);
                        launches++;
                    } else {
                        game.DoPlayerAction(CreatureAction.caMove, dir);
                        game.ProcessGameStep();
                    }
                    if (hero.CurrentField != field || hero.PosX != tx || hero.PosY != ty) {
                        blocked.Add(y * layer.Width + x);
                        path.Clear();
                    }
                }
                RequireSurvival(hero, turn);
                Assert.AreEqual(turn + 1, hero.Turn);
            }
            Assert.AreSame(bridge, hero.CurrentField);
            Assert.Greater(launches, 0);
            Assert.IsFalse(game.BifrostCollapsed);
            Assert.IsTrue(game.IsRagnarok, "Failed to reach Heimdall");
            Console.WriteLine("Reached Heimdall in {0} turns with {1} ship launches", hero.Turn - start, launches);
        }

        public static void StepToShop(NWGameSpace game, Building shop, bool askPassage)
        {
            var hero = game.Player;
            var field = hero.CurrentField;
            int unused;
            int dir = Search(hero.Location, StaticData.FieldWidth, StaticData.FieldHeight, Order,
                (x, y) => (askPassage || field.FindCreature(x, y) == null) &&
                    !field.IsTrap(x, y) && hero.CanMove(field, x, y),
                (x, y) => (shop == null ? field.FindBuilding(x, y) == null : shop.Area.Contains(x, y)) ? 0 : -1, out unused);
            int turn = hero.Turn;
            if (dir == Directions.DtNone || dir == Directions.DtPlace) game.DoPlayerAction(CreatureAction.caWait, 0);
            else game.DoPlayerAction(CreatureAction.caMove, dir);
            game.ProcessGameStep();
            RequireSurvival(hero, turn);
            Assert.Greater(hero.Turn, turn);
        }

        public static void Approach(NWGameSpace game, NWCreature npc, int limit, Func<bool> completed = null, bool allowOccupied = false)
        {
            var targets = new List<NWCreature> { npc };
            var hero = game.Player;
            for (int i = 0; i <= limit; i++) {
                Assert.AreSame(npc.CurrentField, hero.CurrentField);
                Assert.AreEqual(CreatureState.Alive, hero.State);
                Assert.AreEqual(CreatureState.Alive, npc.State);
                if (hero.IsNear(npc.Location) || (completed != null && completed())) return;
                if (i == limit) break;
                NWCreature nearest;
                int dir = NextStep(hero, targets, out nearest, allowOccupied: allowOccupied);
                RequireControl(game);
                // Other actors can briefly block all paths to a moving recipient.
                if (completed == null) Assert.AreNotEqual(Directions.DtNone, dir, "No path to " + npc.Entry.Sign);
                int turn = hero.Turn;
                game.DoPlayerAction(dir == Directions.DtNone ? CreatureAction.caWait : CreatureAction.caMove, dir);
                game.ProcessGameStep();
                RequireSurvival(hero, turn);
                Assert.Greater(hero.Turn, turn, "No progress on turn " + turn);
            }
            Assert.Fail("Could not reach " + npc.Entry.Sign + " in " + limit + " moves");
        }

        public static void ClearAndReturn(NWGameSpace game, NWCreature ally, int limit,
            bool avoidTraps = false, bool requireXP = true, bool fightFume = false, bool useArrows = false)
        {
            Player hero = game.Player;
            int startXP = hero.Experience;
            var field = ally.CurrentField;
            int attacks = 0;
            for (int i = 0; i <= limit; i++) {
                Assert.AreSame(field, hero.CurrentField);
                Assert.AreSame(field, ally.CurrentField);
                Assert.AreEqual(CreatureState.Alive, hero.State, "hero turn " + hero.Turn);
                Assert.AreEqual(CreatureState.Alive, ally.State, "ally turn " + hero.Turn);
                RequireControl(game);
                var targets = new List<NWCreature>();
                for (int j = 0; j < field.Creatures.Count; j++) {
                    var cr = field.Creatures[j];
                    // FieldCleared counts hostile undead as well as living monsters.
                    if (cr != hero && cr != ally && cr.State != CreatureState.Dead && ally.IsEnemy(cr)) {
                        targets.Add(cr);
                    }
                }
                if (fightFume && targets.Exists(cr => cr.Entry.Sign != "WeirdFume"))
                    targets.RemoveAll(cr => cr.Entry.Sign == "WeirdFume");
                if (targets.Count == 0) targets.Add(ally);
                NWCreature target;
                int dir = NextStep(hero, targets, out target, avoidTraps);
                // Moving creatures can block the only door. Let the world advance
                // and retry inside the same action budget.
                var action = dir == Directions.DtNone ? CreatureAction.caWait : CreatureAction.caMove;
                if (dir == Directions.DtPlace) {
                    if (target == ally) {
                        Assert.IsTrue(ally.FieldCleared, "Oldman still sees an enemy");
                        // A generated encounter can be resolved by other creatures.
                        // The fixed combat fixtures must still earn XP themselves.
                        if (requireXP) {
                            Assert.Greater(attacks, 0, "No melee attacks");
                            Assert.Greater(hero.Experience, startXP, "No XP for clearing the forest");
                        } else if (hero.Experience == startXP) {
                            Console.WriteLine("Field cleared without new player XP. No personal kill verified.");
                        }
                        Console.WriteLine("Returned to {0} on turn {1} after {2} melee attacks, HP {3}, XP {4}",
                            ally.Entry.Sign, hero.Turn, attacks, hero.HPCur, hero.Experience);
                        return;
                    }
                    dir = Directions.GetDirByCoords(hero.PosX, hero.PosY, target.PosX, target.PosY);
                    action = CreatureAction.caAttackMelee;
                }
                if (i == limit) {
                    Assert.IsNotNull(target, "No path on turn " + hero.Turn);
                    Assert.Fail("Still pursuing {0} (HP {1}, armor {2}) after {3} melee attacks. Hero ToHit {4}, strength {5}",
                        target.Entry.Sign, target.HPCur, target.ArmorClass, attacks, hero.ToHit, hero.Strength);
                }
                if (fightFume && targets[0].Entry.Sign == "WeirdFume") {
                    if (hero.FindItem("LongBow") == null) {
                        AimAtFume(game, targets, hero.FindItem("Wand_Fire"), EffectID.eid_Fire);
                        continue;
                    }
                    if (hero.FindItem("Arrow") == null) {
                        var ice = hero.FindItem("Wand_Ice");
                        if (ice != null && ice.Bonus > 0)
                            AimAtFume(game, targets, ice, EffectID.eid_Ice);
                        else RecoverArrows(game);
                        continue;
                    }
                }
                if (action == CreatureAction.caAttackMelee &&
                    ((useArrows && hero.FindItem("Arrow") != null) || (fightFume && target.Entry.Sign == "WeirdFume"))) {
                    // A flying creature can occupy a tile that stops projectiles.
                    if (!field.IsBarrier(target.PosX, target.PosY)) {
                        ShootArrow(game, target, dir);
                        continue;
                    }
                    action = CreatureAction.caWait;
                }
                int turn = hero.Turn;
                if (action == CreatureAction.caAttackMelee) attacks++;
                game.DoPlayerAction(action, dir);
                game.ProcessGameStep();
                RequireSurvival(hero, turn);
                Assert.Greater(hero.Turn, turn, "No progress on turn " + turn);
            }
        }

        // Both rays cover the first two tiles. Keep Oldman clear of their full reach.
        private static void AimAtFume(NWGameSpace game, List<NWCreature> targets, Item wand, EffectID effect)
        {
            var hero = game.Player;
            var field = hero.CurrentField;
            int reach = 1 + EffectsData.dbEffects[(int)effect].Magnitude.Max;
            Assert.IsNotNull(wand);
            Assert.Greater(wand.Bonus, 0);
            int turn = hero.Turn, index;
            int dir = Search(hero, Order, false, (x, y) => {
                for (int i = 0; i < targets.Count; i++) {
                    var foe = targets[i];
                    int dx = foe.PosX - x, dy = foe.PosY - y;
                    int distance = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    if (distance < 1 || distance > 2 || dx % distance != 0 || dy % distance != 0) continue;
                    dx /= distance;
                    dy /= distance;
                    if (field.IsBarrier(foe.PosX, foe.PosY) || field.IsBarrier(x + dx, y + dy)) continue;
                    bool safe = true;
                    for (int d = 1; d <= reach; d++) {
                        int tx = x + dx * d, ty = y + dy * d;
                        if (!field.IsValid(tx, ty) || field.IsBarrier(tx, ty)) break;
                        var other = field.FindCreature(tx, ty) as NWCreature;
                        if (other != null && other != hero && !targets.Contains(other)) safe = false;
                    }
                    if (safe) return i;
                }
                return -1;
            }, out index, avoidTraps: true, allowWait: true);
            if (dir == Directions.DtPlace) {
                var foe = targets[index];
                var host = (TestHost)GlobalVars.nwrHost;
                int charges = wand.Bonus, hp = foe.HPCur;
                Assert.IsNull(host.PendingTarget);
                game.DoPlayerAction(CreatureAction.caItemUse, wand.UID);
                Assert.IsNotNull(host.PendingTarget);
                Assert.AreSame(wand, host.PendingTarget.Source);
                Assert.AreEqual(effect, host.PendingTarget.EffID);
                host.AnswerDirection(Directions.GetDirByCoords(hero.PosX, hero.PosY, foe.PosX, foe.PosY));
                Assert.IsNull(host.PendingTarget);
                Assert.AreEqual(charges - 1, wand.Bonus);
                if (effect == EffectID.eid_Ice) {
                    var freeze = foe.Effects.FindEffectByID(effect);
                    Assert.IsNotNull(freeze);
                    Assert.AreEqual(freeze.Magnitude >= 30, foe.State == CreatureState.Dead);
                    Console.WriteLine("Ice on turn {0}, WeirdFume {1}, magnitude {2}, charges {3}",
                        turn, foe.State, freeze.Magnitude, wand.Bonus);
                } else {
                    Assert.IsTrue(foe.State == CreatureState.Dead || foe.HPCur < hp);
                    Console.WriteLine("Fire on turn {0}, WeirdFume {1}, HP {2} to {3}, charges {4}",
                        turn, foe.State, hp, foe.HPCur, wand.Bonus);
                }
            } else game.DoPlayerAction(dir == Directions.DtNone ? CreatureAction.caWait : CreatureAction.caMove, dir);
            game.ProcessGameStep();
            RequireSurvival(hero, turn);
            Assert.AreEqual(turn + 1, hero.Turn);
        }

        // Recover shots that survived impact, one action at a time. Flying enemies
        // can leave arrows on impassable tiles. Search only reachable, safe ground.
        private static void RecoverArrows(NWGameSpace game)
        {
            var hero = game.Player;
            var field = hero.CurrentField;
            int turn = hero.Turn;
            // Strength contributes to ranged accuracy and carrying capacity.
            var potion = hero.FindItem("Potion_Strength");
            if (potion != null && potion.State == ItemState.is_Normal && hero.Strength < 18) {
                int before = hero.Strength, count = potion.Count;
                game.DoPlayerAction(CreatureAction.caItemUse, potion.UID);
                Assert.AreEqual(before + 1, hero.Strength);
                Assert.AreEqual(count - 1, hero.Items.IndexOf(potion) < 0 ? 0 : potion.Count);
                Console.WriteLine("Drank Strength on turn {0}, strength {1} to {2}", turn, before, hero.Strength);
            } else {
                int index;
                int dir = Search(hero, Order, false, (x, y) => {
                    for (int i = 0; i < field.Items.Count; i++) {
                        var item = field.Items[i];
                        if (item.PosX == x && item.PosY == y && item.Entry.Sign == "Arrow" &&
                            item.State == ItemState.is_Normal && hero.CanTake(item, false)) return i;
                    }
                    return -1;
                }, out index, avoidTraps: true, allowWait: true);
                Assert.AreNotEqual(Directions.DtNone, dir, "No reachable arrows on turn " + turn);
                if (dir == Directions.DtPlace) {
                    var arrows = field.Items[index];
                    Assert.AreEqual(hero.Location, arrows.Location);
                    int count = arrows.Count;
                    game.DoPlayerAction(CreatureAction.caItemPickup, arrows.UID);
                    Assert.AreEqual(-1, field.Items.IndexOf(arrows));
                    Assert.AreSame(hero, arrows.Owner);
                    Assert.AreSame(arrows, hero.FindItem("Arrow"));
                    Assert.AreEqual(count, arrows.Count);
                    Console.WriteLine("Recovered Arrow x{0} on turn {1}", count, turn);
                } else game.DoPlayerAction(CreatureAction.caMove, dir);
            }
            game.ProcessGameStep();
            RequireSurvival(hero, turn);
            Assert.AreEqual(turn + 1, hero.Turn);
        }

        // One action per iteration. Recompute the target after changing gear.
        private static void ShootArrow(NWGameSpace game, NWCreature target, int dir)
        {
            var hero = game.Player;
            var bow = hero.FindItem("LongBow");
            var arrows = hero.FindItem("Arrow");
            Assert.IsNotNull(bow);
            Assert.IsNotNull(arrows);
            if (!bow.InUse) {
                var weapon = hero.PrimaryWeapon;
                var shield = hero.GetItemByEquipmentKind(BodypartType.bp_LHand);
                if (weapon != null) VillageShop.Equip(game, weapon, false);
                else if (shield != null) VillageShop.Equip(game, shield, false);
                else VillageShop.Equip(game, bow, true);
                return;
            }
            if (!arrows.InUse) {
                VillageShop.Equip(game, arrows, true);
                return;
            }
            int turn = hero.Turn, hp = target.HPCur, count = arrows.Count;
            game.DoPlayerAction(CreatureAction.caAttackShoot, dir);
            var remaining = hero.FindItem("Arrow");
            Assert.AreEqual(count - 1, remaining == null ? 0 : remaining.Count);
            Assert.AreSame(hero, target.LastAttacker);
            Console.WriteLine("Shot at {5} on turn {0}, HP {1} to {2} at impact, {3}, arrows left {4}",
                turn, hp, target.HPCur, target.State, count - 1, target.Entry.Sign);
            game.ProcessGameStep();
            RequireSurvival(hero, turn);
            Assert.Greater(hero.Turn, turn);
            if (target.State != CreatureState.Dead)
                Assert.Greater(target.HPCur, 0, "Living target after recovery");
        }

        // Answer the same item prompt as InventoryWindow. Do not supply a scroll.
        public static void UseScrollOn(NWGameSpace game, Item scroll, EffectID effect, Item target)
        {
            var hero = game.Player;
            var host = (TestHost)GlobalVars.nwrHost;
            int turn = hero.Turn, count = scroll.Count;
            RequireControl(game);
            Assert.IsNull(host.PendingTarget);
            game.DoPlayerAction(CreatureAction.caItemUse, scroll.UID);
            Assert.IsNotNull(host.PendingTarget);
            Assert.AreEqual(effect, host.PendingTarget.EffID);
            Assert.AreSame(scroll, host.PendingTarget.Source);
            host.AnswerItemTarget(target);
            Assert.IsNull(host.PendingTarget);
            game.ProcessGameStep();
            RequireSurvival(hero, turn);
            Assert.AreEqual(turn + 1, hero.Turn);
            Assert.AreEqual(count - 1, hero.Items.IndexOf(scroll) < 0 ? 0 : scroll.Count);
        }

        public static void RequireControl(NWGameSpace game)
        {
            Assert.AreEqual(TurnState.Wait, game.TurnState, "Forced turn " + game.Player.Turn);
            Assert.IsTrue(game.Player.HasTurn(), "Player cannot act on turn " + game.Player.Turn);
        }

        internal static Action<Player> AfterAction;

        public static void RequireSurvival(Player hero, int turn)
        {
            AfterAction?.Invoke(hero);
            // Death replaces the turn counter with a negative corpse timer.
            if (hero.State == CreatureState.Alive && hero.HPCur > 0) return;
            var messages = ((TestHost)GlobalVars.nwrHost).Messages;
            for (int i = Math.Max(0, messages.Count - 5); i < messages.Count; i++)
                Console.WriteLine(messages[i]);
            Assert.Fail("Hero {0} with {1} HP after turn {2}", hero.State, hero.HPCur, turn);
        }
    }
}
