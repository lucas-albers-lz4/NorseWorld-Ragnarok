using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using BSLib;
using NWR.Creatures;
using NWR.Database;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Universe;
using ZRLib.Core;

namespace NWR.Tests.Integration
{
    // Only plan a single step. Each harness commits it through its own controls.
    internal static partial class FieldPlay
    {
        internal static readonly int[] Order = {
            Directions.DtEast, Directions.DtSouthEast, Directions.DtNorthEast, Directions.DtSouth,
            Directions.DtSouthWest, Directions.DtNorthWest, Directions.DtNorth, Directions.DtWest
        };

        // Wait outside while stock refreshes, then walk to the shop's area.
        internal static int ShopDirection(Player hero, [AllowNull] Building shop, bool askPassage)
        {
            var field = hero.CurrentField;
            return Search(hero.Location, StaticData.FieldWidth, StaticData.FieldHeight, Order,
                (x, y) => (askPassage || field.FindCreature(x, y) == null) &&
                    !field.IsTrap(x, y) && hero.CanMove(field, x, y),
                (x, y) => (shop == null ? field.FindBuilding(x, y) == null : shop.Area.Contains(x, y)) ? 0 : -1, out _);
        }

        internal static int StepThroughCaves(Player hero, ExtPoint goal, bool returning)
        {
            var layer = hero.CurrentField.Layer;
            const int width = StaticData.FieldWidth, height = StaticData.FieldHeight;
            var here = hero.CurrentField.GetLayerTileCoords(hero.Location);
            bool Clear(int x, int y)
            {
                var field = layer.GetField(x / width, y / height);
                int tx = x % width, ty = y % height;
                // Returning, allow distant actors to move out of the way. Check
                // the next square for occupancy before every actual step.
                if (field.FindCreature(tx, ty) != null &&
                    (!returning || Math.Max(Math.Abs(x - here.X), Math.Abs(y - here.Y)) <= 1)) return false;
                return !field.IsTrap(tx, ty) && hero.CanMove(field, tx, ty);
            }

            return Search(here, layer.Width, layer.Height, Order, Clear,
                (x, y) => x == goal.X && y == goal.Y ? 0 : -1, out _);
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

        internal static int StepAcrossDisks(Player hero, int[] order, Func<int, bool> exitColor)
        {
            var field = hero.CurrentField;
            int unused;
            return Search(hero.Location, StaticData.FieldWidth, StaticData.FieldHeight, order,
                (x, y) => {
                    var tile = field.GetTile(x, y);
                    return (tile.ForeBase == PlaceID.pid_cr_Disk || exitColor(tile.BackBase)) && hero.CanMove(field, x, y);
                }, (x, y) => {
                    var tile = field.GetTile(x, y);
                    if (tile.ForeBase == PlaceID.pid_cr_Disk || tile.ForeBase == PlaceID.pid_cr_Disk_Pressed)
                        return -1;
                    return exitColor(tile.BackBase) ? 0 : -1;
                }, out unused);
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

        internal static int StepTowards(Player hero, ExtPoint goal, Func<int, int, int> fallback = null!,
            bool askPassage = false)
        {
            const int W = StaticData.FieldWidth, H = StaticData.FieldHeight;
            var layer = hero.CurrentField.Layer;
            var here = hero.CurrentField.GetLayerTileCoords(hero.Location);
            var moves = hero.Movements;
            int unused;
            Func<int, int, int, int, bool> canStep = (fromX, fromY, x, y) => {
                var f = layer.GetField(x / W, y / H);
                int tx = x % W, ty = y % H;
                var tile = f.GetTile(tx, ty);
                if (tile.BackBase == PlaceID.pid_Space || tile.ForeBase == PlaceID.pid_Vortex ||
                    tile.ForeBase == PlaceID.pid_VortexStrange || f.IsTrap(tx, ty)) return false;
                var npc = (NWCreature)f.FindCreature(tx, ty);
                // MoveTo requests passage across an edge, even from enemies.
                // Plants never yield. Approach them from their own field.
                if (npc != null && (fromX / W != x / W || fromY / H != y / H) &&
                    npc.Entry.Flags.Contains(CreatureFlags.esPlant)) return false;
                // While invisible, try to slip past an adjacent archmage
                // instead of spending repeated turns attacking it.
                if (npc != null && f == hero.CurrentField && f.LandID == GlobalVars.Land_DeepCaves &&
                    npc.Entry.Sign == "Archmage" && hero.IsNear(npc.Location) &&
                    hero.Effects.FindEffectByID(EffectID.eid_Invisibility) != null) return false;
                return f.IsValidMove(tx, ty, moves) && (npc == null || hero.IsEnemy(npc) ||
                    (askPassage && f.LandID == GlobalVars.Land_Village));
            };
            int dir = Search(here, layer.Width, layer.Height, Order, canStep,
                (x, y) => x == goal.X && y == goal.Y ? 0 : -1, out unused);
            if (dir == Directions.DtNone && fallback != null) {
                dir = Search(here, layer.Width, layer.Height, Order, canStep, fallback, out unused);
            }
            return dir;
        }
    }
}
