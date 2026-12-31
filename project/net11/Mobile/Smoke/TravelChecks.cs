using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Mobile;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

internal static class TravelChecks
{
    static void RequireDisk(Midgard app, int turn, string position)
    {
        var p = GlobalVars.nwrGame.Player;
        if (!app.Ready || app.ChoosingLanding || app.Turn != turn || app.Position != position ||
            p.CurrentField.LandID != GlobalVars.Land_Crossroads || p.FindItem("Scroll_Traveling") != null ||
            p.CurrentField.GetTile(p.PosX, p.PosY).ForeBase != PlaceID.pid_cr_Disk_Pressed)
            throw new Exception($"Unsafe Crossroads disk at {app.Position} on turn {app.Turn}");
    }

    static byte[] ReachExit(string root)
    {
        using var setup = new SeededEngine(58);
        using var app = new Midgard(root);
        var game = GlobalVars.nwrGame;
        var hero = game.Player;
        var travel = TestWorld.SpawnItem(hero, "Scroll_Traveling", 1, true);
        travel.State = ItemState.is_Blessed;
        Choice Read()
        {
            var scroll = game.Player.FindItem("Scroll_Traveling");
            var entry = app.Open(new("", Command.Inventory), false).Choices.Single(c => c.Id == scroll.UID);
            return app.Open(entry, false).Choices.Single(c => c.Command == Command.Read);
        }
        var start = app.Checkpoint();
        if (Environment.GetEnvironmentVariable("MIDGARD_TRAVEL_FIXTURE") is string path)
            File.WriteAllBytes(path, start);
        var stale = Read();
        app.Open(new("", Command.Inventory), false);
        if (app.Turn != 0 || hero.FindItem("Scroll_Traveling") != travel)
            throw new Exception("Closing Traveling scroll details committed a turn");
        // An ordinary scroll teleports locally. Only the blessed copy in
        // the checkpoint should take this unconfused hero to the Crossroads.
        travel.State = ItemState.is_Normal;
        var village = hero.CurrentField;
        if (!app.Perform(Read()) || !app.Ready || app.Turn != 1 || hero.CurrentField != village ||
            app.Position == "33, 11" || hero.FindItem("Scroll_Traveling") != null)
            throw new Exception("Ordinary Traveling failed to move within the village");

        app.Restore(start);
        if (app.Perform(stale)) throw new Exception("Accepted Traveling from a stale pack");
        using var trip = new SeededEngine(6);
        var read = Read();
        if (read.OpensPanel || !app.Perform(read) || app.Perform(read) || !app.Ready || app.Turn != 1 ||
            hero.FindItem("Scroll_Traveling") != null || hero.CurrentField.LandID != GlobalVars.Land_Crossroads)
            throw new Exception($"Traveling failed on turn {app.Turn} at {app.Position} land {hero.CurrentField.LandID}");

        RequireDisk(app, 1, "13, 13");
        app.Restore(app.Checkpoint());
        RequireDisk(app, 1, "13, 13");
        // Follow the original slot 8 disks with ordinary directional taps.
        const int ne = 2, east = 5, se = 8;
        int[] pathToRed = [ne, ne, east, ne, se, ne, east, ne, east, se, se, ne,
            ne, east, east, se, east, se, ne, ne, ne, east, east, ne];
        foreach (int step in pathToRed) {
            var disk = hero.CurrentField.GetTile(hero.PosX, hero.PosY);
            int turn = app.Turn;
            app.Act(step);
            if (app.Turn != turn + 1 || disk.ForeBase != PlaceID.pid_Undefined ||
                hero.CurrentField.GetTile(hero.PosX, hero.PosY).ForeBase != PlaceID.pid_cr_Disk_Pressed)
                throw new Exception($"Crossroads did not release the previous disk on turn {app.Turn}");
        }
        RequireDisk(app, 25, "37, 7");
        var disks = app.Checkpoint();
        if (Environment.GetEnvironmentVariable("MIDGARD_CROSSROADS_FIXTURE") is string saved)
            File.WriteAllBytes(saved, disks);
        return disks;
    }

    public static void Run(string root)
    {
        var disks = ReachExit(root);
        // Reopen the saved disks with a new engine as on a cold restart.
        using var setup = new SeededEngine(58);
        using var app = new Midgard(root, disks);
        var hero = GlobalVars.nwrGame.Player;
        const int nw = 0;
        RequireDisk(app, 25, "37, 7");
        app.Act(nw);
        RequireDisk(app, 26, "36, 6");
        var red = hero.CurrentField.GetTile(35, 5);
        if (red.BackBase != PlaceID.pid_cr_r || red.ForeBase != PlaceID.pid_Undefined)
            throw new Exception("Expected an open red exit");
        // Red can also lead to Muspelheim. Exercise the Wasteland outcome.
        using (new SeededEngine(6)) app.Act(nw);
        if (!app.Ready || app.Turn != 27 || hero.CurrentField.LandID != GlobalVars.Land_Wasteland)
            throw new Exception("Expected a Wasteland landing through the red exit");
        var landing = app.Position;
        app.Restore(app.Checkpoint());
        if (!app.Ready || hero.CurrentField.LandID != GlobalVars.Land_Wasteland || app.Position != landing ||
            app.Turn != 27 || hero.FindItem("Scroll_Traveling") != null)
            throw new Exception("Traveling exit changed after restore");
        Console.WriteLine("OK  Local and blessed Traveling, Crossroads restart and red exit into Wasteland");
    }
}
