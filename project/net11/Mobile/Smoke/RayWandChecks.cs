using NWR.Game;
using NWR.Game.Types;
using NWR.Mobile;
using NWR.Tests.Integration;

internal static class RayWandChecks
{
    public static void Run(string root)
    {
        foreach (string sign in new[] { "Wand_Death", "Wand_Fire", "Wand_Ice", "Wand_Flaying", "Wand_Stoning" })
            Check(Path.Combine(root, sign), sign);
    }

    static void Check(string root, string sign)
    {
        using var app = new Midgard(root);
        var game = GlobalVars.nwrGame;
        var wand = TestWorld.SpawnItem(game.Player, sign, 1, true);
        wand.State = ItemState.is_Normal;
        wand.Bonus = 1;
        var touch = new TouchRoute(app);
        Choice Aim()
        {
            var prompt = touch.Option(sign, Command.AimWand);
            var panel = app.Open(prompt, false);
            if (!prompt.OpensPanel || !panel.Choices.Select(c => c.Target).SequenceEqual(new[] { 0, 1, 2, 3, 5, 6, 7, 8 }))
                throw new Exception($"{sign} compass");
            return panel.Choices.Single(c => c.Target == 3);
        }
        var start = app.Checkpoint();
        if (sign == "Wand_Death" && Environment.GetEnvironmentVariable("MIDGARD_DEATH_WAND_FIXTURE") is string path)
            File.WriteAllBytes(path, start);
        var prompt = touch.Option(sign, Command.AimWand);
        var closed = app.Open(prompt, false);
        app.DismissWand(closed);
        if (app.Perform(closed.Choices[0]) || app.Turn != 0 || wand.Bonus != 1)
            throw new Exception("Dismissed compass accepted a direction");
        var canceled = Aim();
        app.Open(new("", Command.Inventory), false);
        if (app.Perform(canceled) || app.Turn != 0 || wand.Bonus != 1)
            throw new Exception("Canceled wand spent a turn or charge");
        void Rejected(Action change)
        {
            var ray = Aim();
            change();
            int charges = wand.Bonus;
            if (app.Perform(ray) || app.Turn != 0 || wand.Bonus != charges ||
                app.Open(new("", Command.Item, wand.UID), false).Choices.Any(c => c.Command == Command.AimWand))
                throw new Exception($"Unavailable {sign} still offered or fired");
        }
        Rejected(() => wand.Identified = false);
        wand.Identified = true;
        Rejected(() => wand.Bonus = 0);
        wand.Bonus = 1;
        Rejected(() => game.Player.DropItem(wand));
        app.Restore(start);
        wand = game.Player.FindItem(sign);
        var stale = Aim();
        app.Restore(start);
        if (app.Perform(stale)) throw new Exception("Reused wand target after reload");
        wand = game.Player.FindItem(sign);
        // Reopening the exact same item option must issue a fresh compass.
        prompt = touch.Option(sign, Command.AimWand);
        var prior = app.Open(prompt, false);
        var current = app.Open(prompt, false);
        app.DismissWand(prior);
        if (app.Perform(prior.Choices[0])) throw new Exception("Reused a replaced compass");
        var west = current.Choices.Single(c => c.Target == 3);
        if (app.Perform(west with { Target = 4 }) || !app.Perform(west) || app.Perform(west) ||
            app.Turn != 1 || wand.Bonus != 0 ||
            app.Open(new("", Command.Item, wand.UID), false).Choices.Any(c => c.Command == Command.AimWand))
            throw new Exception($"{sign} must spend its last charge exactly once");
        app.DismissWand(current);
        Console.WriteLine($"OK  {sign} compass, cancellation, reload and final charge");
    }
}
