using System;
using System.Collections.Generic;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using ZRLib.Core;

namespace NWR.Tests.Integration
{
    // The driver sees the full field. Only normal move and melee actions affect it.
    internal static class FieldPlay
    {
        private static readonly int[] Order = {
            Directions.DtEast, Directions.DtSouthEast, Directions.DtNorthEast, Directions.DtSouth,
            Directions.DtSouthWest, Directions.DtNorthWest, Directions.DtNorth, Directions.DtWest
        };

        private static int NextStep(Player hero, List<NWCreature> targets, out NWCreature nearest)
        {
            int index;
            int step = Search(hero, Order, false, (x, y) => {
                for (int i = 0; i < targets.Count; i++) {
                    if (Math.Abs(targets[i].PosX - x) <= 1 && Math.Abs(targets[i].PosY - y) <= 1)
                        return i;
                }
                return -1;
            }, out index);
            nearest = targets[index];
            return step;
        }

        private static readonly int[] PitOrder = {
            Directions.DtNorth, Directions.DtEast, Directions.DtNorthEast, Directions.DtSouthEast,
            Directions.DtSouth, Directions.DtWest, Directions.DtSouthWest, Directions.DtNorthWest
        };

        // Occupied tiles are valid here. A movement command may spend the turn in melee.
        public static int StepToPit(Player hero)
        {
            int unused;
            return Search(hero, PitOrder, true, (x, y) =>
                hero.CurrentField.GetTile(x, y).ForeBase == PlaceID.pid_SmallPit ? 0 : -1, out unused);
        }

        // Search one distance at a time. Rank breaks ties, with -1 for non-goal tiles.
        // Recompute after each turn because opponents and destinations can move.
        private static int Search(Player hero, int[] order, bool allowCombat,
            Func<int, int, int> rank, out int best)
        {
            int width = StaticData.FieldWidth, height = StaticData.FieldHeight;
            var field = hero.CurrentField;
            var queue = new Queue<int>();
            var first = new int[width, height];
            queue.Enqueue(hero.PosY * width + hero.PosX);
            first[hero.PosX, hero.PosY] = Directions.DtPlace;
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
                        if ((!allowCombat && field.FindCreature(nx, ny) != null) || !hero.CanMove(field, nx, ny)) continue;
                        first[nx, ny] = first[x, y] == Directions.DtPlace ? dir : first[x, y];
                        queue.Enqueue(ny * width + nx);
                    }
                }
                if (step != Directions.DtNone) return step;
            }
            throw new InvalidOperationException("No reachable target on turn " + hero.Turn);
        }

        public static void Approach(NWGameSpace game, NWCreature npc, int limit)
        {
            var targets = new List<NWCreature> { npc };
            var hero = game.Player;
            for (int i = 0; i <= limit; i++) {
                Assert.AreSame(npc.CurrentField, hero.CurrentField);
                Assert.AreEqual(CreatureState.Alive, hero.State);
                Assert.AreEqual(CreatureState.Alive, npc.State);
                if (hero.IsNear(npc.Location)) return;
                if (i == limit) break;
                NWCreature nearest;
                int dir = NextStep(hero, targets, out nearest);
                int turn = hero.Turn;
                game.DoPlayerAction(CreatureAction.caMove, dir);
                game.ProcessGameStep();
                Assert.Greater(hero.Turn, turn, "No progress on turn " + turn);
            }
            Assert.Fail("Could not reach " + npc.Entry.Sign + " in " + limit + " moves");
        }

        public static void ClearAndReturn(NWGameSpace game, NWCreature ally, int limit)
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
                var targets = new List<NWCreature>();
                for (int j = 0; j < field.Creatures.Count; j++) {
                    var cr = field.Creatures[j];
                    if (cr != hero && cr != ally && cr.State == CreatureState.Alive && ally.IsEnemy(cr))
                        targets.Add(cr);
                }
                if (targets.Count == 0) targets.Add(ally);
                NWCreature target;
                int dir = NextStep(hero, targets, out target);
                var action = CreatureAction.caMove;
                if (dir == Directions.DtPlace) {
                    if (target == ally) {
                        Assert.IsTrue(ally.FieldCleared);
                        Assert.Greater(attacks, 0);
                        Assert.Greater(hero.Experience, startXP);
                        Console.WriteLine("Returned to {0} on turn {1} after {2} melee attacks, HP {3}, XP {4}",
                            ally.Entry.Sign, hero.Turn, attacks, hero.HPCur, hero.Experience);
                        return;
                    }
                    dir = Directions.GetDirByCoords(hero.PosX, hero.PosY, target.PosX, target.PosY);
                    action = CreatureAction.caAttackMelee;
                    attacks++;
                }
                if (i == limit) break;
                int turn = hero.Turn;
                game.DoPlayerAction(action, dir);
                game.ProcessGameStep();
                Assert.Greater(hero.Turn, turn, "No progress on turn " + turn);
            }
            Assert.Fail("Did not clear the field and return within " + limit + " actions");
        }
    }
}
