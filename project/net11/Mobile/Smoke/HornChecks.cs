using NWR.Game;
using NWR.Items;
using NWR.Mobile;
using NWR.Tests.Integration.Scenarios;

internal static class HornChecks
{
    public static void Run(string root)
    {
        using var seed = new SeededEngine(58);
        using var app = new Midgard(root);
        var game = GlobalVars.nwrGame;
        // Stage possession of the existing horn without creating a duplicate.
        var aspenth = game.FindCreature(GlobalVars.cid_Aspenth);
        var horn = aspenth.FindItem("Gjall");
        game.Player.Items.Add((Item)aspenth.Items.Extract(horn), false);
        horn.Owner = game.Player;
        var start = app.Checkpoint();
        if (Environment.GetEnvironmentVariable("MIDGARD_GJALL_FIXTURE") is string path)
            File.WriteAllBytes(path, start);
        var touch = new TouchRoute(app);
        Choice Confirm()
        {
            var prompt = touch.Option("Gjall", Command.ConfirmGjall);
            var answer = app.Open(prompt, false).Choices.Single();
            if (!prompt.OpensPanel || answer.OpensPanel || answer.Command != Command.SoundGjall)
                throw new Exception("Gjall confirmation missing");
            return answer;
        }

        var canceled = Confirm();
        app.Open(new("", Command.Inventory), false);
        if (app.Perform(canceled) || app.Perform(new("", Command.SoundGjall, horn.UID)) ||
            game.IsRagnarok || app.Turn != 0) throw new Exception("Unconfirmed Gjall");
        var stale = Confirm();
        app.Restore(start);
        if (app.Perform(stale) || game.IsRagnarok || app.Turn != 0)
            throw new Exception("Stale Gjall confirmation");
        var accepted = Confirm();
        touch.Commit(accepted);
        if (app.Perform(accepted) || !game.IsRagnarok || app.Turn != 1)
            throw new Exception("Gjall must start the battle exactly once");
        app.Restore(app.Checkpoint());
        var carried = game.Player.FindItem("Gjall");
        if (!game.IsRagnarok || app.Turn != 1 || carried?.Owner != game.Player ||
            app.Open(new("", Command.Item, carried.UID), false).Choices.Any(c => c.Command == Command.ConfirmGjall))
            throw new Exception("Gjall or battle lost after reload");
        Console.WriteLine("OK  Gjall cancellation, confirmed battle and retained horn across reload");
    }
}
