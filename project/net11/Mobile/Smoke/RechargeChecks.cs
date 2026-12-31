using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Mobile;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

internal static class RechargeChecks
{
    public static void Run(string root)
    {
        using var seed = new SeededEngine(57);
        using var app = new Midgard(root);
        var game = GlobalVars.nwrGame;
        const string source = "Scroll_Recharging", target = "Wand_Wishing";
        var scroll = TestWorld.SpawnItem(game.Player, source, 1, true);
        var wand = TestWorld.SpawnItem(game.Player, target, 1, true);
        scroll.State = wand.State = ItemState.is_Normal;
        wand.Bonus = 0;
        var start = app.Checkpoint();
        if (Environment.GetEnvironmentVariable("MIDGARD_RECHARGE_FIXTURE") is string path)
            File.WriteAllBytes(path, start);
        var touch = new TouchRoute(app);

        Choice Aim()
        {
            var read = touch.Option(source, Command.AimItemScroll);
            var options = app.Open(read, false).Choices;
            if (options.Any(c => c.Target == read.Id)) throw new Exception("Recharging offered its own scroll");
            return options.Single(c => c.Command == Command.ApplyItemScroll && c.Target == game.Player.FindItem(target).UID);
        }

        var cancelled = Aim();
        app.Open(new("", Command.Inventory), false);
        if (app.Perform(cancelled) || app.Turn != 0 || wand.Bonus != 0 || game.Player.FindItem(source) != scroll)
            throw new Exception("Recharging cancelled incorrectly");
        var changed = Aim();
        wand.Bonus = 2;
        if (app.Perform(changed)) throw new Exception("Stale charge count accepted");
        var previous = Aim();
        app.Restore(start);
        if (app.Perform(previous) || app.Turn != 0) throw new Exception("Accepted pre-reload target");
        touch.Commit(Aim());
        app.Restore(app.Checkpoint());
        if (app.Turn != 1 || game.Player.FindItem(source) != null || game.Player.FindItem(target).Bonus != 1)
            throw new Exception("Empty wishing wand did not gain one charge");

        app.Restore(start);
        game.Player.FindItem(target).Bonus = 2;
        game.Player.AddEffect(EffectID.eid_Confusion, ItemState.is_Normal, EffectAction.ea_Persistent, 5, "");
        touch.Commit(Aim());
        if (game.Player.FindItem(target).Bonus != 0 || game.Player.FindItem(source) != null || app.Turn != 1)
            throw new Exception("Confused Recharging bypassed the engine drain");
        Console.WriteLine("OK  Recharging cancellation, stale charge count, empty wish wand, reload and confusion");
    }
}
