using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Universe;
using ZRLib.Core;
using ZRLib.Map;

namespace NWR.Mobile;

public sealed partial class Midgard
{
    public int HpPercent => Math.Clamp(100 * game.Player.HPCur / Math.Max(1, (int)game.Player.HPMax_Renamed), 0, 100);
    public int MpPercent => Math.Clamp(100 * game.Player.MPCur / Math.Max(1, (int)game.Player.MPMax), 0, 100);
    public int Level => game.Player.Level;
    public int Satiety => game.Player.Satiety;
    public string Food => $"{L("Food", "Еда")} {Math.Max(0, Satiety)}";
    public int Hunger => Dead || game.Player.Prowling || GlobalVars.Debug_Divinity ? 0 :
        Satiety <= 150 ? 3 : Satiety <= 200 ? 2 : Satiety <= 300 ? 1 : 0;
    public string Warning => Hunger switch {
        3 => L("Starving! Eat now · Risk of fainting", "Голодание! Поешьте · Риск обморока"),
        2 => L("Hungry! Eat before you faint", "Голод! Поешьте до обморока"),
        1 => L("Food running low · Find a meal", "Мало еды · Найдите пищу"),
        _ => ""
    };

    public string Hint { get; private set; } = "";
    public bool Walking => route.Count != 0;
    public bool Aiming => aim != null;
    public string MapMessage => Aiming ? Hint : Walking ? L("Walking · Tap to stop", "Идёте · Нажмите для остановки") :
        Hint.Length != 0 ? Hint : Message;
    // Breadth first, preferring cardinal moves on ties. Do not look through fog
    // or use an undiscovered trap as a pathfinding oracle.
    static readonly int[] WalkOrder = [1, 3, 5, 7, 0, 2, 6, 8];
    readonly Queue<(int x, int y)> route = new();
    NWField? walkingField;
    int expectedX, expectedY, initialHp, initialHunger;
    Panel? aim;
    readonly Dictionary<(int x, int y), Choice> targets = new();
    uint tint;
    bool ray;

    void ResetTouch()
    {
        CancelTouch();
        pinned = null;
    }

    public void CancelTouch()
    {
        route.Clear();
        walkingField = null;
        DismissWand(aim);
        aim = null;
        targets.Clear();
        Hint = "";
    }

    public Panel? DirectionList()
    {
        var menu = aim;
        // A selected wand must keep the original capability until fired or dismissed.
        aim = null;
        targets.Clear();
        Hint = "";
        return menu;
    }

    public Choice? Tap(int col, int row, bool inspect = false)
    {
        if (Walking) { CancelTouch(); return null; }
        if ((uint)col >= Columns || (uint)row >= Rows || Dead)
            return null;
        var p = game.Player;
        int dx = col - Columns / 2, dy = row - Rows / 2;
        int x = p.PosX + dx, y = p.PosY + dy;
        if (ChoosingLanding || inspect) {
            CancelTouch();
            return new("", Command.Inspect, col, row);
        }
        if (!Ready)
            return null;
        if (Aiming) {
            if (!targets.TryGetValue((x, y), out var target)) {
                Hint = L("Tap a marked target or cancel.", "Нажмите на цель или отмените.");
                return null;
            }
            DirectionList();
            return target;
        }
        Hint = "";
        if (dx == 0 && dy == 0)
            return new("", Command.Character);
        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) == 1)
            return new("", Command.Step, (dy + 1) * 3 + dx + 1);
        if (!Plan(x, y))
            return null;
        return NextStep();
    }

    bool Safe(int x, int y)
    {
        var p = game.Player;
        var f = p.CurrentField;
        return f.IsValid(x, y) && f.GetTile(x, y) is NWTile t && t.HasState(BaseTile.TS_SEEN)
            && t.FogID == 0 && !t.Trap_Discovered && t.BackBase != PlaceID.pid_Lava
            && t.ForeBase is not (PlaceID.pid_LavaPool or PlaceID.pid_Vortex or PlaceID.pid_VortexStrange)
            && f.FindCreature(x, y) == null && f.CanStepAutomatically(p, x, y);
    }

    bool Danger() => Visible(false, includeUndead: true).Any(c => c.IsEnemy(game.Player) || game.Player.IsEnemy(c));

    bool Plan(int x, int y)
    {
        var p = game.Player;
        if (Hunger >= 2 || Danger() || game.ThokkRemovalPending) {
            Hint = L("Travel unsafe · Take single steps", "Опасно · Идите по одной клетке");
            return false;
        }
        var start = (x: p.PosX, y: p.PosY);
        var pending = new Queue<(int x, int y)>();
        var prev = new Dictionary<(int, int), (int, int)> { [start] = start };
        pending.Enqueue(start);
        while (pending.TryDequeue(out var cell)) {
            if (cell == (x, y)) {
                var path = new Stack<(int, int)>();
                for (var at = cell; at != start; at = prev[at])
                    path.Push(at);
                foreach (var step in path)
                    route.Enqueue(step);
                walkingField = p.CurrentField;
                (expectedX, expectedY) = start;
                initialHp = p.HPCur;
                initialHunger = Hunger;
                return true;
            }
            foreach (int i in WalkOrder) {
                var next = (cell.x + i % 3 - 1, cell.y + i / 3 - 1);
                if (prev.ContainsKey(next) || !Safe(next.Item1, next.Item2))
                    continue;
                prev[next] = cell;
                pending.Enqueue(next);
            }
        }
        Hint = L("No clear route · Hold to inspect", "Нет пути · Удерживайте для осмотра");
        return false;
    }

    public Choice? NextStep()
    {
        var p = game.Player;
        if (!route.TryPeek(out var next))
            return null;
        if (!Ready || ChoosingLanding || game.ThokkRemovalPending || p.CurrentField != walkingField ||
            (p.PosX, p.PosY) != (expectedX, expectedY) || p.HPCur < initialHp || Hunger > initialHunger ||
            !Safe(next.x, next.y) || Danger()) {
            CancelTouch();
            return null;
        }
        route.Dequeue();
        (expectedX, expectedY) = next;
        return new("", Command.Step, (next.y - p.PosY + 1) * 3 + next.x - p.PosX + 1);
    }

    sealed record TargetShot(Shot Shot, NWCreature Victim) : Choice("", Command.AimedShot);

    bool FireAt(TargetShot selected)
    {
        var p = game.Player;
        var s = selected.Shot;
        var c = selected.Victim;
        if (Turn != s.Turn || !p.TryPrepareShot(out var weapon, out var ammo, out _, out _) ||
            weapon != s.Weapon || ammo != s.Projectile || !Visible(false, true).Contains(c) ||
            !p.CanShoot(c) || !p.HasViableShot(c, weapon))
            return false;
        var ext = new EffectExt();
        ext.SetParam(EffectParams.ep_Creature, c);
        game.DoPlayerAction(CreatureAction.caAttackShoot, 0, ext);
        game.ProcessGameStep(delayForcedTurn: false);
        return true;
    }

    public bool AimOnMap(Choice source, Panel panel)
    {
        if (!Ready || ChoosingLanding || panel.Choices.Length == 0)
            return false;
        var p = game.Player;
        var f = p.CurrentField;
        EffectID effect = EffectID.eid_None;
        ray = false;
        targets.Clear();
        tint = 0xff8bf0ff;
        if (panel.Choices[0] is Shot shot) {
            tint = 0xffffd46a;
            foreach (var c in Visible(false, true))
                if (p.CanShoot(c) && p.HasViableShot(c, shot.Weapon))
                    targets[(c.PosX, c.PosY)] = new TargetShot(shot, c);
            if (targets.Count == 0)
                return false;
        } else if (source.Command == Command.Aim && Parameters(source.Id).IsRequire(EffectParams.ep_Creature)) {
            foreach (var c in Visible(false, true))
                if (panel.Choices.FirstOrDefault(o => o.Target == c.UID) is { } option)
                    targets[(c.PosX, c.PosY)] = option;
            if (targets.Count == 0)
                return false;
        } else {
            if (panel.Choices.Length != 8)
                return false;
            if (source is WandAim wand)
                effect = wand.Wand.Entry.Effects[0].EffID;
            else if (source.Command == Command.AimGem)
                effect = EffectID.eid_BlackGemUse;
            else if (source.Command == Command.Aim && Parameters(source.Id).IsRequire(EffectParams.ep_Direction) &&
                EffectsData.dbEffects[source.Id].Flags.Contains(EffectFlags.ef_Ray))
                effect = (EffectID)source.Id;
            else
                return false;

            ray = true;
            tint = effect switch {
                EffectID.eid_Fire => 0xffff9458,
                EffectID.eid_BlackGemUse => 0xffe795ff,
                EffectID.eid_Death => 0xffff7193,
                _ => 0xff86e8ff
            };
            // Rays start on the adjacent tile. Show potential reach without rolling range or revealing fog.
            int reach = 1 + EffectsData.dbEffects[(int)effect].Magnitude.Max;
            foreach (var option in panel.Choices) {
                int dx = option.Target % 3 - 1, dy = option.Target / 3 - 1;
                for (int d = 1; d <= reach; d++) {
                    int x = p.PosX + d * dx, y = p.PosY + d * dy;
                    // Always allow the initial direction, even into darkness or across an edge.
                    if (d == 1)
                        targets[(x, y)] = option;
                    if (!f.IsValid(x, y) || f.GetTile(x, y) is not NWTile t ||
                        !t.HasState(BaseTile.TS_SEEN) || t.FogID != 0)
                        break;
                    targets[(x, y)] = option;
                    if (f.IsBarrier(x, y) || (effect == EffectID.eid_BlackGemUse &&
                        f.FindCreature(x, y) is NWCreature c && game.IsCreatureVisible(c, t)))
                        break;
                }
            }
            if (targets.Count == 0)
                return false;
        }
        aim = panel;
        Hint = effect == EffectID.eid_BlackGemUse ? L("Tap a path · Range varies", "Нажмите на луч · Дальность меняется") :
            ray ? L("Tap a path · Range varies · Rays may reflect", "Нажмите на луч · Дальность меняется · Возможно отражение")
            : L("Tap a marked creature", "Нажмите на отмеченное существо");
        return true;
    }

    void PaintAim()
    {
        if (!Aiming)
            return;
        var p = game.Player;
        for (int row = 0; row < Rows; row++)
            for (int col = 0; col < Columns; col++) {
                int dx = col - Columns / 2, dy = row - Rows / 2;
                if (dx == 0 && dy == 0)
                    continue;
                int origin = row * H * PixelWidth + col * W;
                if (!targets.ContainsKey((p.PosX + dx, p.PosY + dy))) {
                    Shade(origin, 135);
                    continue;
                }
                bool occupant = Occupant(col, row) != null;
                int sx = Math.Sign(dx), sy = Math.Sign(dy);
                bool adjacent = Math.Max(Math.Abs(dx), Math.Abs(dy)) == 1;
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++) {
                        double u = x - 15.5, v = (y - 14.5) * W / H;
                        double r = u * u + v * v;
                        double along = u * sx + v * sy, across = Math.Abs(u * sy - v * sx);
                        bool arrow = adjacent && along >= -5 && along <= 7 && across <= (8 - along) * 0.65;
                        if (occupant ? r is > 162 and < 221 || (r > 100 && (Math.Abs(u) < 1 || Math.Abs(v) < 1)) :
                            ray && (across < 1.5 || arrow))
                            frame[origin + y * PixelWidth + x] = unchecked((int)tint);
                    }
            }
    }
}
