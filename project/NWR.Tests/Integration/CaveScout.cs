using System;
using System.Collections.Generic;
using NUnit.Framework;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Universe;
using ZRLib.Core;
using ZRLib.Map;

namespace NWR.Tests.Integration
{
    // Remember only observed terrain. Beyond a field edge, try a step without
    // consulting the next field. No actor lookup or item selection by identity.
    internal sealed class CaveScout
    {
        private static readonly int[] Order = {
            Directions.DtSouthEast, Directions.DtEast, Directions.DtSouth, Directions.DtNorthEast,
            Directions.DtNorth, Directions.DtSouthWest, Directions.DtWest, Directions.DtNorthWest
        };
        private const int W = StaticData.FieldWidth, H = StaticData.FieldHeight;
        private readonly int originX, originY, width, height;
        private readonly bool cave;
        private readonly bool[] seen, open, goal;
        private readonly int[] blocked;

        private CaveScout(Player player, bool cave)
        {
            this.cave = cave;
            originX = player.Field.X;
            originY = player.Field.Y;
            // Midgard (2,2) through (4,4), then just the cave arrival field.
            width = cave ? W : 3 * W;
            height = cave ? H : 3 * H;
            seen = new bool[width * height];
            open = new bool[seen.Length];
            goal = new bool[seen.Length];
            blocked = new int[seen.Length];
        }

        private int Observe(Player player)
        {
            var field = player.CurrentField;
            int left = (player.Field.X - originX) * W;
            int top = (player.Field.Y - originY) * H;
            Assert.AreEqual(cave ? GlobalVars.Layer_Svartalfheim1 : GlobalVars.Layer_Midgard, player.LayerID);
            Assert.IsTrue(left >= 0 && left < width && top >= 0 && top < height, "Left search area");
            for (int y = 0; y < H; y++) {
                for (int x = 0; x < W; x++) {
                    var tile = (NWTile)field.GetTile(x, y);
                    if (!tile.HasState(BaseTile.TS_SEEN)) continue;
                    int cell = (top + y) * width + left + x;
                    seen[cell] = true;
                    // Apply the map's visibility rule for hidden traps.
                    if (field.IsTrap(x, y)) {
                        open[cell] = !tile.Trap_Discovered && field.GetTileMovements(tile.BackBase).HasIntersect(player.Movements);
                    } else {
                        open[cell] = player.CanMove(field, x, y) && tile.ForeBase != PlaceID.pid_Vortex
                            && tile.ForeBase != PlaceID.pid_VortexStrange;
                    }
                    goal[cell] = cave ? field.FindItem(x, y) is Item : tile.ForeBase == PlaceID.pid_StairsDown;
                }
            }
            return (top + player.PosY) * width + left + player.PosX;
        }

        // Prefer a reachable sighting. Otherwise explore the nearest unseen
        // boundary, favoring progress toward the documented stairs field.
        private int NextStep(int start)
        {
            var queue = new Queue<int>();
            var first = new int[seen.Length];
            var distance = new int[seen.Length];
            queue.Enqueue(start);
            first[start] = Directions.DtPlace;
            int best = int.MaxValue, step = Directions.DtNone;
            while (queue.Count > 0) {
                int here = queue.Dequeue();
                if (goal[here]) return first[here];
                foreach (int dir in Order) {
                    int x = here % width + Directions.Data[dir].DX;
                    int y = here / width + Directions.Data[dir].DY;
                    if (x < 0 || y < 0 || x >= width || y >= height) continue;
                    int cell = y * width + x;
                    if (first[cell] != 0 || blocked[cell] >= 6) continue;
                    int move = here == start ? dir : first[here];
                    if (!seen[cell]) {
                        int remaining = cave ? 0 : Math.Max(0, 2 * W - x) + Math.Max(0, 2 * H - y);
                        int score = distance[here] + 2 * remaining + 20 * blocked[cell];
                        if (score < best) {
                            best = score;
                            step = move;
                        }
                    } else if (open[cell]) {
                        first[cell] = move;
                        distance[cell] = distance[here] + 1;
                        queue.Enqueue(cell);
                    }
                }
            }
            return step;
        }

        private void Explore(NWGameSpace game, int limit)
        {
            var player = game.Player;
            int waits = 0;
            for (int i = 0; i <= limit; i++) {
                int start = Observe(player);
                int dir = NextStep(start);
                if (dir == Directions.DtPlace) return;
                Assert.Less(i, limit, "Search limit at " + player.Location);
                if (dir == Directions.DtNone) {
                    // WaitTurn restores circular vision. A shop door can also reopen.
                    Assert.Less(waits++, 8, "No route from " + player.Location);
                    Act(game, CreatureAction.caWait, 0);
                    continue;
                }
                var field = player.CurrentField;
                var pos = player.Location;
                Act(game, CreatureAction.caMove, dir);
                if (field != player.CurrentField) {
                    Console.WriteLine("Entered {0} at {1} on turn {2}", player.Field, player.Location, player.Turn);
                } else if (pos.Equals(player.Location)) {
                    // A blind step may meet a wall. Melee can also leave us in place.
                    blocked[start + Directions.Data[dir].DY * width + Directions.Data[dir].DX]++;
                }
            }
        }

        internal static void Descend(NWGameSpace game)
        {
            var player = game.Player;
            new CaveScout(player, false).Explore(game, 600);
            Act(game, CreatureAction.caMove, Directions.DtNadir);
            Assert.AreEqual(GlobalVars.Layer_Svartalfheim1, player.LayerID);
            Console.WriteLine("Descended on turn {0} with {1} HP at {2} {3}",
                player.Turn, player.HPCur, player.Field, player.Location);
        }

        internal static int GroundCount(Player player)
        {
            int count = 0;
            var items = player.CurrentField.Items;
            for (int i = 0; i < items.Count; i++) {
                if (items[i].Location.Equals(player.Location)) count += items[i].Count;
            }
            return count;
        }

        internal static void Collect(NWGameSpace game)
        {
            var player = game.Player;
            new CaveScout(player, true).Explore(game, 150);
            var field = player.CurrentField;
            Assert.IsTrue(field.GetTile(player.PosX, player.PosY).HasState(BaseTile.TS_SEEN));
            var item = field.FindItem(player.PosX, player.PosY) as Item;
            Assert.IsNotNull(item);
            Assert.IsTrue(player.CanTake(item, false), "Inventory would refuse the pickup");
            string sign = item.Entry.Sign;
            int count = item.Count;
            Assert.Greater(count, 0, sign);
            float weight = player.TotalWeight + item.Weight;
            int expected = Quests.QuestAcquisitionTests.CountItems(player, sign) + count;
            Console.WriteLine("Taking {0} x{1}, bonus {2}, identified {3}, weight {4}",
                sign, count, item.Bonus, item.Identified, item.Weight);
            int turn = player.Turn;
            Act(game, CreatureAction.caItemPickup, item.UID);
            Assert.AreEqual(turn + 1, player.Turn);
            Assert.AreEqual(-1, field.Items.IndexOf(item));
            Assert.AreEqual(expected, Quests.QuestAcquisitionTests.CountItems(player, sign));
            Assert.AreEqual(weight, player.TotalWeight, 0.001);
        }

        private static void Act(NWGameSpace game, CreatureAction action, int arg)
        {
            FieldPlay.RequireControl(game);
            int turn = game.Player.Turn;
            game.DoPlayerAction(action, arg);
            game.ProcessGameStep();
            FieldPlay.RequireSurvival(game.Player, turn);
            Assert.Greater(game.Player.Turn, turn, "No progress on turn " + turn);
        }
    }
}
