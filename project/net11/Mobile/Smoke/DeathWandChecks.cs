using NWR.Game;
using NWR.Game.Types;
using NWR.Mobile;
using NWR.Tests.Integration;

internal static class DeathWandChecks
{
    public static void Run(string root)
    {
        using var app = new Midgard(root);
        var game = GlobalVars.nwrGame;
        var wand = TestWorld.SpawnItem(game.Player, "Wand_Death", 1, true);
        wand.State = ItemState.is_Normal;
        wand.Bonus = 1;
        var touch = new TouchRoute(app);
        Choice Aim()
        {
            var prompt = touch.Option("Wand_Death", Command.AimDeath);
            var panel = app.Open(prompt, false);
            if (!prompt.OpensPanel || !panel.Choices.Select(c => c.Target).SequenceEqual(new[] { 0, 1, 2, 3, 5, 6, 7, 8 }))
                throw new Exception("Death wand compass");
            return panel.Choices.Single(c => c.Target == 3);
        }
        var start = app.Checkpoint();
        if (Environment.GetEnvironmentVariable("MIDGARD_DEATH_WAND_FIXTURE") is string path)
            File.WriteAllBytes(path, start);
        var canceled = Aim();
        app.Open(new("", Command.Inventory), false);
        if (app.Perform(canceled) || app.Turn != 0 || wand.Bonus != 1)
            throw new Exception("Canceled wand spent a turn or charge");
        var stale = Aim();
        app.Restore(start);
        if (app.Perform(stale)) throw new Exception("Reused wand target after reload");
        wand = game.Player.FindItem("Wand_Death");
        var west = Aim();
        if (app.Perform(west with { Target = 4 }) || !app.Perform(west) || app.Perform(west) ||
            app.Turn != 1 || wand.Bonus != 0 ||
            app.Open(new("", Command.Item, wand.UID), false).Choices.Any(c => c.Command == Command.AimDeath))
            throw new Exception("Death wand must spend its last charge exactly once");
        Console.WriteLine("OK  Death wand compass, cancellation, reload and final charge");
    }
}
