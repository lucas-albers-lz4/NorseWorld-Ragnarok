using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Mobile;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Map;

internal static class MeleeChecks
{
    public static void Run(string root)
    {
        using var seed = new SeededEngine(57);
        using var app = new Midgard(root);
        var hero = GlobalVars.nwrGame.Player;
        NWCreature Guard() => (NWCreature)hero.CurrentField.FindCreature(34, 11);
        Panel Targets()
        {
            var actions = app.Open(new("", Command.Actions), false);
            var melee = actions.Choices.Single(c => c.Command == Command.Melee && c.OpensPanel);
            return app.Open(melee, false);
        }
        Choice Confirm()
        {
            var guard = Guard();
            var target = Targets().Choices.Single(c => c.Command == Command.ConfirmMelee && c.Id == guard.UID);
            var confirm = app.Open(target, false);
            if (!target.OpensPanel || !confirm.Text.Contains(target.Label)) throw new Exception("Missing melee warning");
            return confirm.Choices.Single(c => c.Command == Command.Attack && !c.OpensPanel);
        }

        var start = app.Checkpoint();
        var cancelled = Confirm();
        app.Open(new("", Command.Inspect, 6, 4), false);
        if (app.Perform(cancelled) || app.Perform(new("", Command.Attack, Guard().UID)))
            throw new Exception("Accepted cancelled or forged attack");

        var hidden = Confirm();
        hero.CurrentField.GetTile(34, 11).ExcludeState(BaseTile.TS_SEEN);
        if (app.Perform(hidden) || Targets().Choices.Any(c => c.Id == Guard().UID))
            throw new Exception("Accepted an unseen target");
        app.Restore(start);

        var moved = Confirm();
        var field = hero.CurrentField;
        var guard = Guard();
        guard.TransferTo(hero.LayerID, field.Coords.X, field.Coords.Y, 35, 11, StaticData.MapArea, true, false);
        if (app.Perform(moved) || app.Position != "33, 11" || app.Turn != 0)
            throw new Exception("Attacking an empty square must not walk instead");
        var vampire = field.AddCreature(34, 11, GlobalVars.nwrGame.FindDataEntry("Vampire").GUID);
        if (app.Perform(moved) || Targets().Choices.Any(c => c.Id == guard.UID))
            throw new Exception("Accepted a replacement or distant guard");

        // Undead are active combatants. Even a confirmed attack must stop
        // if the target disappears from view or dies before the final tap.
        if (vampire.State != CreatureState.Undead) throw new Exception("Expected an undead Vampire");
        if (Environment.GetEnvironmentVariable("MIDGARD_VAMPIRE_FIXTURE") is string path)
            File.WriteAllBytes(path, app.Checkpoint());
        Choice AimVampire()
        {
            var target = Targets().Choices.Single(c => c.Command == Command.ConfirmMelee && c.Id == vampire.UID);
            return app.Open(target, false).Choices.Single(c => c.Command == Command.Attack);
        }
        var unseen = AimVampire();
        var tile = field.GetTile(34, 11);
        tile.ExcludeState(BaseTile.TS_SEEN);
        if (app.Perform(unseen) || Targets().Choices.Any(c => c.Id == vampire.UID) || app.Turn != 0)
            throw new Exception("Accepted an unseen Vampire");
        tile.IncludeState(BaseTile.TS_SEEN);
        var dead = AimVampire();
        vampire.Death("", null);
        if (app.Perform(dead) || Targets().Choices.Any(c => c.Id == vampire.UID) || app.Turn != 0)
            throw new Exception("Accepted a dead Vampire");
        app.Restore(start);

        var previous = Confirm();
        app.Restore(start);
        if (app.Perform(previous)) throw new Exception("Accepted a strike across restore");
        var strike = Confirm();
        if (app.Perform(strike with { Id = 0 }) || app.Turn != 0 || !app.Perform(strike) ||
            app.Perform(strike) || app.Position != "33, 11" || app.Turn != 1)
            throw new Exception("Expected one deliberate melee attack");
        Console.WriteLine("OK  Melee confirmation, cancellation, visibility, moved targets and stale attacks");
    }
}
