using System;
using System.Collections.Generic;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Quests;
using NWR.Universe;
using ZRLib.Core;
using ZRLib.Map;

namespace NWR.Tests.Integration
{
    // Remember only observed terrain. Beyond a field edge, try a step without
    // consulting the next field. The Temple route recognizes Time Stop on sight.
    internal sealed class CaveScout
    {
        private static readonly int[] Order = {
            Directions.DtSouthEast, Directions.DtEast, Directions.DtSouth, Directions.DtNorthEast,
            Directions.DtNorth, Directions.DtSouthWest, Directions.DtWest, Directions.DtNorthWest
        };
        private const int W = StaticData.FieldWidth, H = StaticData.FieldHeight;
        private readonly int originX, originY, width, height;
        private enum Aim { Surface, Loot, Stairs, Hole, Temple, East, Wand }
        private readonly Aim aim;
        private readonly int layer;
        private readonly bool forDelivery, searchNorth;
        private readonly int[] sightings;
        // Normal Phasing lasts 11–35 turns. Leave room for drinking and
        // crossing the Bazaar's outer wall before the effect wears off.
        private const int EastTarget = W - 8;
        // A thicker eastern wall can require a longer, riskier Phase.
        private const int LongCrossing = W - 18;
        private bool allowLongCrossing;
        private int captive, lastBlockCount;
        private bool besideCaptive;
        private bool UndergroundSearch { get { return aim == Aim.Stairs || aim == Aim.Hole; } }
        private readonly bool[] seen, open, goal;
        private readonly int[] blocked;

        private CaveScout(Player player, Aim aim, bool forDelivery = false)
        {
            this.forDelivery = forDelivery;
            searchNorth = player.Field.Y < 2;
            this.aim = aim;
            layer = player.LayerID;
            // The forest leg can now start at Oldman, away from the village.
            bool local = aim == Aim.Temple || aim == Aim.East;
            originX = local ? player.Field.X : aim == Aim.Surface ? 2 : 0;
            originY = local ? player.Field.Y : aim == Aim.Surface ? 2 : 0;
            width = local ? W : 3 * W;
            height = local ? H : 3 * H;
            seen = new bool[width * height];
            open = new bool[seen.Length];
            goal = new bool[seen.Length];
            blocked = new int[seen.Length];
            if (aim == Aim.Temple) sightings = new int[seen.Length];
        }

        private int Observe(Player player)
        {
            var field = player.CurrentField;
            int left = (player.Field.X - originX) * W;
            int top = (player.Field.Y - originY) * H;
            Assert.AreEqual(layer, player.LayerID);
            besideCaptive = false;
            Assert.IsTrue(left >= 0 && left < width && top >= 0 && top < height, "Left search area");
            for (int y = 0; y < H; y++) {
                for (int x = 0; x < W; x++) {
                    var tile = (NWTile)field.GetTile(x, y);
                    bool visible = tile.HasState(BaseTile.TS_SEEN);
                    // The map also shows visited terrain after reloading a pickup.
                    bool remember = UndergroundSearch || aim == Aim.East || aim == Aim.Wand;
                    if (!visible && !(remember && tile.HasState(BaseTile.TS_VISITED))) continue;
                    int cell = (top + y) * width + left + x;
                    seen[cell] = true;
                    // Apply the map's visibility rule for hidden traps.
                    if (field.IsTrap(x, y)) {
                        open[cell] = !tile.Trap_Discovered && field.GetTileMovements(tile.BackBase).HasIntersect(player.Movements);
                    } else {
                        open[cell] = player.CanMove(field, x, y) && tile.ForeBase != PlaceID.pid_Vortex
                            && tile.ForeBase != PlaceID.pid_VortexStrange;
                    }
                    if (aim == Aim.Wand) {
                        if (!visible) continue;
                        // Follow visible enemies regardless of what they might be carrying.
                        var npc = field.FindCreature(x, y) as NWCreature;
                        goal[cell] = (npc != null && npc != player && player.Space.IsCreatureVisible(npc, tile)
                                      && player.IsEnemy(npc)) || (field.FindItem(x, y) as Item)?.Kind == ItemKind.ik_Wand;
                        if (x == player.PosX && y == player.PosY) goal[cell] = WandAtFeet(player) != null;
                    } else if (aim == Aim.East) {
                        goal[cell] = x >= EastTarget;
                    } else if (captive != 0) {
                        var npc = field.FindCreature(x, y) as NWCreature;
                        // Captives can change position. A remembered tile guides
                        // the search only until we can see it or the captive again.
                        goal[cell] = false;
                        if (npc == null || !player.Space.IsCreatureVisible(npc, tile) ||
                            (npc.CLSID != GlobalVars.cid_Ketill && npc.CLSID != GlobalVars.cid_Agnar && npc.CLSID != GlobalVars.cid_Haddingr)) {
                            sightings[cell] = 0;
                            continue;
                        }
                        int id = npc.CLSID;
                        if (sightings[cell] != id) {
                            int previous = Array.IndexOf(sightings, id);
                            if (previous >= 0) {
                                sightings[previous] = 0;
                                goal[previous] = false;
                            } else {
                                Console.WriteLine("Observed {0} at {1} on turn {2}", npc.Entry.Sign, npc.Location, player.Turn);
                            }
                            sightings[cell] = id;
                        }
                        goal[cell] = id == captive;
                        if (goal[cell] && player.IsNear(npc.Location)) besideCaptive = true;
                    } else if (aim == Aim.Loot) {
                        goal[cell] = field.FindItem(x, y) is Item;
                    } else if (tile.ForeBase == GateType) {
                        goal[cell] = true;
                    } else if (visible) {
                        // An item seen earlier might have been taken by a monster.
                        goal[cell] = UndergroundSearch && !forDelivery && (field.FindItem(x, y) as Item)?.Entry.Sign == "Scroll_TimeStop";
                    }
                }
            }
            return (top + player.PosY) * width + left + player.PosX;
        }

        private int GateType {
            get {
                if (aim == Aim.Hole) return PlaceID.pid_HoleDown;
                if (aim == Aim.Temple) return PlaceID.pid_HoleUp;
                return PlaceID.pid_StairsDown;
            }
        }

        private int DistanceToField(int x, int y)
        {
            if (aim == Aim.East) return Math.Max(0, EastTarget - x);
            if (aim == Aim.Surface) return Math.Max(0, 2 * W - x) + Math.Max(0, 2 * H - y);
            // Continue north if the wand hunt already took us away from the
            // entrance row. Otherwise sweep east. Neither direction is guaranteed.
            if (aim == Aim.Stairs && forDelivery) return searchNorth ? y : width - 1 - x;
            if (aim == Aim.Hole || aim == Aim.Wand) return Math.Max(0, Math.Max(W - x, x - 2 * W + 1)) + Math.Max(0, 2 * H - y);
            return 0; // The stairs to Deep Caves can be in any of the nine fields.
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
            int east = start, frontierX = -1;
            while (queue.Count > 0) {
                int here = queue.Dequeue();
                if (goal[here]) return first[here];
                if (allowLongCrossing && (here % W > east % W || (here % W == east % W && here < east)))
                    east = here;
                foreach (int dir in Order) {
                    int x = here % width + Directions.Data[dir].DX;
                    int y = here / width + Directions.Data[dir].DY;
                    if (x < 0 || y < 0 || x >= width || y >= height) continue;
                    int cell = y * width + x;
                    bool corridor = seen[cell] && (UndergroundSearch || aim == Aim.Temple);
                    if (first[cell] != 0 || blocked[cell] >= (corridor ? 28 : 6)) continue;
                    int move = here == start ? dir : first[here];
                    if (!seen[cell]) {
                        if (allowLongCrossing) frontierX = Math.Max(frontierX, x);
                        int remaining = DistanceToField(x, y);
                        int score = distance[here] + 2 * remaining + 20 * blocked[cell];
                        // Finish searching this pocket before trying a blind
                        // crossing for the first pickup. A cave can be empty
                        // on our side of a field boundary.
                        if (aim == Aim.Loot && (x / W != start % width / W || y / H != start / width / H))
                            score += seen.Length;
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
            // No reachable sighting at the usual distance, and no
            // unexplored step farther east. Try the best floor we saw.
            if (allowLongCrossing && east % W >= LongCrossing && east % W >= frontierX)
                return first[east];
            return step;
        }

        private bool UseSupplies(NWGameSpace game, int start)
        {
            var player = game.Player;
            var field = player.CurrentField;
            var cure = player.FindItem("Potion_Curing");
            if (cure != null && (!forDelivery || lastBlockCount == 0) && player.Effects.FindEffectByID(EffectID.eid_Fever) != null) {
                Console.WriteLine("Drinking cure for fever on turn " + player.Turn);
                int before = QuestAcquisitionTests.CountItems(player, "Potion_Curing");
                // An enemy can inflict a new fever during the same world step.
                FieldPlay.RequireControl(game);
                int turn = player.Turn;
                game.DoPlayerAction(CreatureAction.caItemUse, cure.UID);
                Assert.AreEqual(before - 1, QuestAcquisitionTests.CountItems(player, "Potion_Curing"));
                Assert.IsNull(player.Effects.FindEffectByID(EffectID.eid_Fever));
                game.ProcessGameStep();
                FieldPlay.RequireSurvival(player, turn);
                Assert.AreEqual(turn + 1, player.Turn);
                if (player.Effects.FindEffectByID(EffectID.eid_Fever) != null)
                    Console.WriteLine("New fever on turn " + player.Turn);
                return true;
            }
            if (forDelivery) return OdinRoute.EatIfHungry(game, 350);
            // Only the original Temple route recognizes an unknown Time Stop scroll.
            var stop = player.FindItem("Scroll_TimeStop");
            if (aim == Aim.Hole && lastBlockCount >= 15 && stop != null && !game.TimeStop) {
                int before = QuestAcquisitionTests.CountItems(player, "Scroll_TimeStop");
                Act(game, CreatureAction.caItemUse, stop.UID);
                Assert.AreEqual(before - 1, QuestAcquisitionTests.CountItems(player, "Scroll_TimeStop"));
                Assert.IsTrue(game.TimeStop);
                Console.WriteLine("Time stopped on turn {0}, duration {1}", player.Turn,
                    player.Effects.FindEffectByID(EffectID.eid_TimeStop).Duration);
                return true;
            }
            if (!goal[start] || field.GetTile(player.PosX, player.PosY).ForeBase == GateType) return false;
            goal[start] = false;
            if (field.GetTile(player.PosX, player.PosY).HasState(BaseTile.TS_SEEN)) {
                var item = field.FindItem(player.PosX, player.PosY) as Item;
                if (item != null && item.Entry.Sign == "Scroll_TimeStop") {
                    Console.WriteLine("Taking Time Stop on turn {0}, identified {1}", player.Turn, item.Identified);
                    QuestAcquisitionTests.Collect(player, item);
                }
            }
            return true;
        }

        private void Explore(NWGameSpace game, int limit)
        {
            var player = game.Player;
            int waits = 0;
            for (int i = 0; i <= limit; i++) {
                ResumeControl(game);
                if (forDelivery && aim == Aim.Hole && i == 8) {
                    QuestAcquisitionTests.DrinkProtection(game);
                    ResumeControl(game);
                }
                int start = Observe(player);
                if (besideCaptive) return;
                if (UndergroundSearch && i < limit && UseSupplies(game, start)) continue;
                int dir = NextStep(start);
                if (dir == Directions.DtPlace) {
                    Assert.AreEqual(0, captive, "Walked onto a remembered captive tile");
                    return;
                }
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
                lastBlockCount = 0;
                if (field != player.CurrentField) {
                    Console.WriteLine("Entered {0} at {1} on turn {2}", player.Field, player.Location, player.Turn);
                } else if (pos.Equals(player.Location)) {
                    // A blind step may meet a wall. Melee can also leave us in place.
                    int cell = start + Directions.Data[dir].DY * width + Directions.Data[dir].DX;
                    lastBlockCount = ++blocked[cell];
                }
            }
        }

        internal static void Descend(NWGameSpace game)
        {
            var player = game.Player;
            new CaveScout(player, Aim.Surface).Explore(game, 600);
            Act(game, CreatureAction.caMove, Directions.DtNadir);
            Assert.AreEqual(GlobalVars.Layer_Svartalfheim1, player.LayerID);
            Console.WriteLine("Descended on turn {0} with {1} HP at {2} {3}",
                player.Turn, player.HPCur, player.Field, player.Location);
        }

        internal static void ScoutForSpear(NWGameSpace game, int slot, bool forDelivery = false)
        {
            var player = game.Player;
            Assert.AreEqual(GlobalVars.Layer_Svartalfheim1, player.LayerID);
            foreach (var target in new[] { Aim.Stairs, Aim.Hole }) {
                var scout = new CaveScout(player, target, forDelivery);
                scout.Explore(game, 2500);
                Assert.AreEqual(scout.GateType, player.CurrentField.GetTile(player.PosX, player.PosY).ForeBase);
                Console.WriteLine("Found {0} at {1} {2} on turn {3}", target, player.Field, player.Location, player.Turn);
                var field = player.CurrentField;
                var tile = player.Location;
                Act(game, CreatureAction.caMove, Directions.DtNadir);
                ResumeControl(game);
                Assert.AreEqual(target == Aim.Stairs ? GlobalVars.Land_DeepCaves : GlobalVars.Land_Temple,
                    player.CurrentField.LandID);
                game.SaveGame(slot++);
                if (target == Aim.Hole) {
                    RetrieveSpear(game, climbBack: !forDelivery);
                    if (forDelivery) return;
                    Assert.AreSame(field, player.CurrentField);
                    Assert.AreEqual(tile, player.Location);
                }
            }
        }

        // Return the number of searches started from an earlier sighting.
        internal static int RetrieveSpear(NWGameSpace game, bool climbBack = true, bool observeCaptives = true)
        {
            var player = game.Player;
            var temple = player.CurrentField;
            Assert.AreEqual(GlobalVars.Land_Temple, temple.LandID);
            var entrance = player.Location;
            QuestAcquisitionTests.CollectAt(player, "LazlulRope", entrance.X, entrance.Y);
            var scout = new CaveScout(player, Aim.Temple);
            int remembered = 0;
            int[] captives = { GlobalVars.cid_Ketill, GlobalVars.cid_Agnar, GlobalVars.cid_Haddingr };
            int[] choices = { RS.rs_Ketill_DrownHim, RS.rs_Agnar_KickOutStump, RS.rs_Haddingr_TwistSpear };
            for (int i = 0; i < captives.Length; i++) {
                if (observeCaptives) {
                    scout.captive = captives[i];
                    Array.Clear(scout.goal, 0, scout.goal.Length);
                    Array.Clear(scout.blocked, 0, scout.blocked.Length);
                    int cell = Array.IndexOf(scout.sightings, scout.captive);
                    if (cell >= 0) {
                        remembered++;
                        scout.goal[cell] = true;
                        Console.WriteLine("Returning to sighting at ({0},{1})", cell % W, cell / W);
                    }
                    scout.Explore(game, 400);
                    Assert.IsTrue(scout.besideCaptive);
                }
                SacrificeRouteTests.Resolve(game, captives[i], choices[i], i == 2);
            }
            Assert.AreEqual(QuestItemState.None, game.CheckQuestItem(GlobalVars.iid_Gungnir, GlobalVars.cid_Odin));
            var spear = QuestAcquisitionTests.CollectAt(player, "Gungnir", player.PosX, player.PosY);
            Console.WriteLine("Picked up Gungnir on turn " + player.Turn);
            Assert.AreEqual(QuestItemState.Founded, game.CheckQuestItem(GlobalVars.iid_Gungnir, GlobalVars.cid_Odin));
            if (!climbBack) return remembered;
            scout.captive = 0;
            Array.Clear(scout.goal, 0, scout.goal.Length);
            scout.Explore(game, 250);
            Assert.AreEqual(entrance, player.Location);
            Assert.IsNotNull(player.FindItem("LazlulRope"));
            Act(game, CreatureAction.caMove, Directions.DtZenith);
            Assert.AreEqual(GlobalVars.Land_DeepCaves, player.CurrentField.LandID);
            Assert.AreSame(player, spear.Owner);
            return remembered;
        }

        private static void ResumeControl(NWGameSpace game)
        {
            if (game.TurnState != TurnState.Skip) return;
            var hero = game.Player;
            Console.WriteLine("Forced turns at {0}, prowling {1}", hero.Turn, hero.Prowling);
            // A final Done step can still be pending when the effect ends.
            for (int i = 0; game.TurnState != TurnState.Wait; i++) {
                Assert.Less(i, 100, "Forced turn limit");
                int turn = hero.Turn;
                game.ProcessGameStep();
                FieldPlay.RequireSurvival(hero, turn);
            }
            FieldPlay.RequireControl(game);
            Console.WriteLine("Control returned on turn {0}, {1}, pack {2}", hero.Turn, hero.Entry.Sign, hero.Items.Count);
            Assert.Greater(hero.Items.Count, 0, "Lost the pack during forced turns");
        }

        private static Item WandAtFeet(Player hero)
        {
            using (var pile = hero.CurrentField.Items.SearchListByPos(hero.PosX, hero.PosY)) {
                for (int i = 0; i < pile.Count; i++)
                    if (pile[i].Kind == ItemKind.ik_Wand) return pile[i];
            }
            return null;
        }

        internal static Item DiscoverWish(NWGameSpace game)
        {
            var hero = game.Player;
            var host = (TestHost)GlobalVars.nwrHost;
            var scout = new CaveScout(hero, Aim.Wand);
            for (int attempt = 0; attempt < 15; attempt++) {
                ResumeControl(game);
                Item wand = null;
                for (int i = 0; i < hero.Items.Count; i++) {
                    var item = hero.Items[i];
                    if (item.Kind != ItemKind.ik_Wand) continue;
                    if (item.Identified && item.Entry.Sign != "Wand_Wishing") continue;
                    wand = item;
                    break;
                }
                if (wand == null) {
                    scout.Explore(game, 1000);
                    Assert.IsTrue(hero.CurrentField.GetTile(hero.PosX, hero.PosY).HasState(BaseTile.TS_SEEN));
                    wand = WandAtFeet(hero);
                    Assert.IsNotNull(wand);
                    QuestAcquisitionTests.Collect(hero, wand);
                    ResumeControl(game);
                }
                Assert.AreSame(hero, wand.Owner);
                Assert.IsNull(host.PendingInput);
                Assert.IsNull(host.PendingTarget);
                Console.WriteLine("Trying {0} at {1} {2} on turn {3}", wand.GetName(false), hero.Field, hero.Location, hero.Turn);
                int charges = wand.Bonus;
                QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, wand.UID);
                if (charges == 0) {
                    Assert.AreEqual(-1, hero.Items.IndexOf(wand));
                    Assert.IsNull(host.PendingInput);
                    Console.WriteLine("Empty wand consumed on turn " + hero.Turn);
                    continue;
                }
                Assert.IsTrue(wand.Identified);
                Assert.AreEqual(charges - 1, wand.Bonus);
                Console.WriteLine("Revealed {0} on turn {1}, {2} to {3} charges", wand.Entry.Sign, hero.Turn, charges, wand.Bonus);
                if (host.PendingInput != null) {
                    Assert.AreEqual("Wand_Wishing", wand.Entry.Sign);
                    Assert.IsNotNull(hero.Memory.Find("Wand_Wishing"));
                    int rings = QuestAcquisitionTests.CountItems(hero, "Ring_Invisibility");
                    host.Answer("ring of invisibility");
                    Assert.AreEqual(rings + 1, QuestAcquisitionTests.CountItems(hero, "Ring_Invisibility"));
                    ResumeControl(game);
                    return wand;
                }
                host.CancelTarget();
            }
            throw new InvalidOperationException("No wish within 15 wand attempts");
        }

        internal static void ApproachEastWall(NWGameSpace game, bool allowLongCrossing)
        {
            Assert.AreEqual(GlobalVars.Land_Temple, game.Player.CurrentField.LandID);
            var scout = new CaveScout(game.Player, Aim.East) { allowLongCrossing = allowLongCrossing };
            scout.Explore(game, 400);
            Assert.GreaterOrEqual(game.Player.PosX, allowLongCrossing ? LongCrossing : EastTarget);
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
            new CaveScout(player, Aim.Loot).Explore(game, 150);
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
            Console.WriteLine("Taking {0} x{1}, identified {2}, weight {3}",
                item.GetName(false), count, item.Identified, item.Weight);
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
