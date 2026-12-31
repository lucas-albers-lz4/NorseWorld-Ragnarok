using NWR.Game;
using NWR.Game.Types;
using NWR.Mobile;
using NWR.Tests.Integration;
using NWR.Universe;
using ZRLib.Map;

internal static class InspectionChecks
{
    public static void Run(string root)
    {
        using var app = new Midgard(root);
        var game = GlobalVars.nwrGame;
        var p = game.Player;
        var field = p.CurrentField;
        Panel Look(int x, int y) => app.Open(new("", Command.Inspect, x-p.PosX+5, y-p.PosY+4), false);
        var guard = app.Open(new("", Command.InspectMap), false).Choices.Single(c => c.Id == 6 && c.Target == 4);
        var info = app.Open(guard, false);
        if (info.Title != "Terrain · 34, 11" || !info.Text.Contains(guard.Label))
            throw new Exception("Missing occupied tile");
        app.Act(4);
        var bird = TestWorld.PlaceCreatureNearPlayer(game, 141); // Halcyon
        var tile = (NWTile)field.GetTile(bird.PosX, bird.PosY);
        tile.IncludeState(BaseTile.TS_SEEN);
        string Read() => Look(bird.PosX, bird.PosY).Text;
        tile.Background = PlaceID.pid_Grass;
        tile.Foreground = PlaceID.pid_Mountain;
        var mountain = Read();
        if (!mountain.Contains(bird.Name) || !mountain.Contains("mountain", StringComparison.OrdinalIgnoreCase))
            throw new Exception("Occupied mountain: " + mountain);
        tile.Foreground = 0;
        var grass = Read();
        tile.Foreground = PlaceID.pid_PitTrap;
        tile.Trap_Discovered = false;
        if (Read() != grass) throw new Exception("Concealed trap disclosed");
        tile.Trap_Discovered = true;
        if (Read() == grass) throw new Exception("Discovered trap missing");
        tile.Foreground = 0;
        tile.Background = PlaceID.pid_Water;
        if (!Read().Contains("water", StringComparison.OrdinalIgnoreCase)) throw new Exception(Read());
        tile.Background = PlaceID.pid_Floor;
        var floor = Read();
        tile.Foreground = PlaceID.pid_DoorN;
        if (Read() == floor || !Read().Contains(bird.Name)) throw new Exception("Doorway missing");
        tile.FogID = PlaceID.pid_Fog;
        var fog = Read();
        tile.Foreground = PlaceID.pid_Mountain;
        if (Read() != fog || !fog.Contains("obscured")) throw new Exception("Fog disclosure");
        tile.FogID = 0;
        tile.ExcludeState(BaseTile.TS_SEEN);
        if (!Read().Contains("out of sight") || Read().Contains("mountain") || app.Turn != 1)
            throw new Exception("Unseen terrain or inspection cost");
        Console.WriteLine("OK  Occupied terrain, fog, hidden traps and free inspection");
    }
}
