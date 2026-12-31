using NWR.Game;
using NWR.Game.Types;
using NWR.Mobile;
using NWR.Tests.Integration;
using ZRLib.Core;

internal static class DrainingChecks
{
    public static void Run(string root)
    {
        using var app = new Midgard(root);
        var hero = GlobalVars.nwrGame.Player;
        // Suppress ordinary recovery so removing the ring cannot hide a free heal.
        hero.Strength = 8;
        var ring = TestWorld.SpawnItem(hero, "Ring_Draining", 1, true);
        ring.State = ItemState.is_Normal;
        string clue = BaseLocale.GetStr(RS.rs_DrainingWarning);
        if (!app.Perform(new("", Command.Equip, ring.UID)) || !ring.InUse ||
            app.Message != clue || !app.Health.StartsWith("HP 29/29 "))
            throw new Exception($"First drain: {app.Health}, {app.Message}");

        app.Restore(app.Checkpoint());
        if (app.Message == clue) throw new Exception("Repeated drain clue on restore");
        for (int tick = 2; tick <= 6; tick++) {
            app.Act(4);
            string expected = tick == 6 ? "HP 28/28 " : "HP 29/29 ";
            if (!app.Health.StartsWith(expected) || app.Message == clue)
                throw new Exception($"Drain tick {tick}: {app.Health}, {app.Message}");
        }
        ring = hero.FindItem("Ring_Draining");
        if (!app.Perform(new("", Command.Remove, ring.UID)) || ring.InUse)
            throw new Exception("Could not remove draining ring");
        app.Restore(app.Checkpoint());
        if (!app.Health.StartsWith("HP 28/30 "))
            throw new Exception($"After removal: {app.Health}");
        Console.WriteLine("OK  Draining warning, health display and removal across reloads");
    }
}
