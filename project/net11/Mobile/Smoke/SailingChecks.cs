using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Mobile;
using NWR.Tests.Integration;

internal static class SailingChecks
{
    public static void Run(string root)
    {
        using var app = new Midgard(root);
        var game = GlobalVars.nwrGame;
        // Use the original sea, shore and ship. Stage the approach and one
        // relic on open water, away from combat and without granting Swimming.
        var sea = game.GetField(GlobalVars.Layer_Midgard, 5, 7);
        TestWorld.ClearCreatures(sea);
        game.Player.TransferTo(GlobalVars.Layer_Midgard, 5, 7, 26, 6, StaticData.MapArea, true, false);
        var ship = (Item)sea.Items.FindByCLSID(GlobalVars.iid_Skidbladnir);
        int helmId = game.FindDataEntry("KnowledgeHelm").GUID;
        sea.AddItem(28, 7, helmId);
        if (ship == null || sea.LandID != GlobalVars.Land_SlaeterSea || game.Player.InWater ||
            sea.GetTile(27, 7).BackBase != PlaceID.pid_Water || sea.GetTile(28, 7).BackBase != PlaceID.pid_Water ||
            game.Player.CanMove(sea, 27, 7)) throw new Exception("Expected shore and open sea beside Skidbladnir");

        Choice Pickup(Item item) => app.Open(new("", Command.Ground), false).Choices
            .Single(c => c.Command == Command.PickUp && c.Id == item.UID);
        Choice[] Options()
        {
            var ship = game.Player.FindItem("Skidbladnir");
            var entry = app.Open(new("", Command.Inventory), false).Choices
                .Single(c => c.Command == Command.Item && c.Id == ship.UID);
            return app.Open(entry, false).Choices;
        }
        Choice Aim() => Options().Single(c => c.Command == Command.AimShip);
        Choice Southeast() => app.Open(Aim(), false).Choices.Single(c => c.Label == "↘  Southeast");
        if (!app.Perform(Pickup(ship)) || ship.Owner != game.Player || app.Turn != 1)
            throw new Exception("Could not pick up the ship on shore");
        var shore = app.Checkpoint();
        if (Environment.GetEnvironmentVariable("MIDGARD_SAIL_FIXTURE") is string path)
            File.WriteAllBytes(path, shore);

        var aim = Aim();
        var panel = app.Open(aim, false);
        if (!aim.OpensPanel || !panel.Choices.Select(c => c.Target).SequenceEqual(new[] { 0, 1, 2, 3, 5, 6, 7, 8 }))
            throw new Exception("Ship compass");
        var launch = panel.Choices.Single(c => c.Target == 8);
        if (app.Perform(launch with { Target = 4 }) || app.Perform(launch with { Id = game.Player.PrimaryWeapon.UID }) ||
            app.Perform(new("", Command.LaunchShip, ship.UID, 8))) throw new Exception("Invalid ship launch");
        app.Open(new("", Command.Inventory), false);
        if (app.Perform(launch) || app.Turn != 1 || app.Position != "26, 6" || game.Player.Sail)
            throw new Exception("Cancelled launch changed the voyage");

        launch = Southeast();
        app.Restore(shore);
        if (app.Perform(launch) || app.Open(aim, false).Choices.Length != 0) throw new Exception("Stale launch after restore");
        aim = Aim();
        var west = app.Open(aim, false).Choices.Single(c => c.Target == 3);
        if (!app.Perform(west) || app.Turn != 2 || app.Position != "26, 6" || game.Player.Sail ||
            app.Open(aim, false).Choices.Length != 0)
            throw new Exception("Launching over dry land bypassed the engine");

        app.Restore(shore);
        launch = Southeast();
        if (!app.Perform(launch) || app.Perform(launch) || app.Turn != 2 || !game.Player.Sail || app.Position != "27, 7")
            throw new Exception("Could not launch onto the sea in one turn");
        app.Restore(app.Checkpoint());
        ship = game.Player.FindItem("Skidbladnir");
        if (!game.Player.Sail || Options().Any(c => c.Command is Command.Drop or Command.AimShip) ||
            app.Perform(new("", Command.Drop, ship.UID)) || app.Turn != 2)
            throw new Exception("Active ship could be dropped or launched again");
        app.Act(5);
        var helm = (Item)game.Player.CurrentField.Items.FindByCLSID(helmId);
        if (app.Position != "28, 7" || !app.Perform(Pickup(helm)) || app.Turn != 4 ||
            !game.Player.Sail || helm.Owner != game.Player) throw new Exception("Pickup while sailing");
        app.Restore(app.Checkpoint());
        if (!game.Player.Sail || game.Player.FindItem("KnowledgeHelm")?.Owner != game.Player ||
            game.Player.FindItem("Skidbladnir")?.Owner != game.Player)
            throw new Exception("Lost cargo or ship on reload");
        app.Act(3);
        app.Act(0);
        if (game.Player.Sail || app.Turn != 6 || app.Position != "26, 6" || !Options().Any(c => c.Command == Command.AimShip))
            throw new Exception("Did not disembark on shore");
        Console.WriteLine("OK  Skidbladnir launch, cancellation, cargo pickup afloat, reload and disembarkation");
    }
}
