using NWR.Game;
using NWR.Game.Types;
using NWR.Mobile;
using NWR.Tests.Integration;

internal static class TouchMapChecks
{
    public static void Run(string root)
    {
        using var app = new Midgard(root);
        static void Check(bool ok, string reason)
        {
            if (!ok)
                throw new Exception(reason);
        }
        var p = GlobalVars.nwrGame.Player;
        foreach (var (cols, rows) in new[] { (9, 17), (37, 19), (21, 5) }) {
            app.Resize(cols, rows);
            Check(app.Render().Length == 32 * cols * 30 * rows, "Viewport size");
            var hold = app.Tap(cols / 2 + 1, rows / 2, true);
            Check(hold?.Command == Command.Inspect && app.Open(hold, false).Title.Contains("34, 11") && app.Turn == 0, "Hold moved");
        }

        var start = app.Checkpoint();
        p.Satiety = 301;
        var first = app.Tap(10, 4);
        Check(first != null && app.Perform(first) && app.Turn == 1 && app.Position == "33, 12", "Immediate travel");
        Check(app.NextStep() == null && !app.Walking && app.Hunger == 1, "Travel crossed warning");
        p.Satiety = 200;
        var wand = TestWorld.SpawnItem(p, "Wand_Fire", 1, true);
        wand.State = ItemState.is_Normal;
        wand.Bonus = 3;
        var low = app.Checkpoint();
        if (Environment.GetEnvironmentVariable("MIDGARD_HUNGER_FIXTURE") is string path)
            File.WriteAllBytes(path, low);
        app.Restore(low);
        p = GlobalVars.nwrGame.Player;
        Check(app.Hunger == 2 && app.Warning.Contains("Hungry") && app.Tap(10, 4) == null, "Lost hunger on restore");
        p.Satiety = 150;
        Check(app.Hunger == 3 && app.Warning.Contains("Starving"), "Fainting warning");
        var meal = app.Shortcut(app.Quick);
        Check(meal?.Command == Command.Use && app.Perform(meal) && app.Hunger == 0, "Eat shortcut");
        app.Restore(low);
        p = GlobalVars.nwrGame.Player;
        var use = new TouchRoute(app).Option("Wand_Fire", Command.AimWand);
        var entry = app.Open(new("", Command.Inventory), false).Choices.Single(c => c.Id == use.Id && c.Command == Command.Item);
        app.Pin(entry);
        Check(app.Shortcut(app.Quick)?.Command == Command.AimWand && app.Turn == 1, "Wand shortcut");
        var panel = app.Open(use, false);
        Check(app.AimOnMap(use, panel), "Map aim");
        app.Render();
        Check(app.Tap(8, 3) == null && app.Aiming && app.Turn == 1, "Off-axis aim");
        app.CancelTouch();
        Check(!app.Perform(panel.Choices[0]) && app.Turn == 1, "Canceled wand");
        Check(app.AimOnMap(use, app.Open(use, false)), "Repeat aim");
        var shot = app.Tap(10, 4);
        Check(shot?.Command == Command.FireWand && shot.Target == 7 && app.Perform(shot) &&
            p.FindItem("Wand_Fire").Bonus == 2 && app.Turn == 2, "Tap distant ray");
        app.Restore(start);
        Check(app.Tap(10, 4) != null && app.Walking && app.Tap(10, 2) == null && !app.Walking && app.Turn == 0, "Stop costs a turn");
        Console.WriteLine("OK  Touch map, hunger thresholds and reload, quick meal, aim and cancellation");
    }
}
