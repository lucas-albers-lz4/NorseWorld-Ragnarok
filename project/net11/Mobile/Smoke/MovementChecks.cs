using BSLib;
using NWR.Game;
using NWR.Game.Types;
using NWR.Mobile;
using NWR.Universe;
using ZRLib.Map;

internal static class MovementChecks
{
    public static void Run(string root)
    {
        using var app = new Midgard(root);
        var game = GlobalVars.nwrGame;
        var field = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
        field.Items.Clear();
        field.Creatures.Clear();
        field.FillBackground(PlaceID.pid_Grass);
        field.FillForeground(PlaceID.pid_Undefined);
        field.Normalize();
        game.Player.TransferTo(field.Layer.EntryID, 4, 4, 10, 10, StaticData.MapArea, true, false);
        var start = app.Checkpoint();

        // Use world coordinates as the oracle. A redraw recenters the map after every step.
        foreach (var (x, y) in new[] { (6, 6), (10, 6), (14, 6), (5, 10),
                                       (15, 10), (6, 14), (10, 14), (14, 14) }) {
            app.Restore(start);
            int dx = Math.Sign(x - 10), dy = Math.Sign(y - 10);
            int steps = Math.Max(Math.Abs(x - 10), Math.Abs(y - 10));
            int initial = app.Turn;
            for (int i = 0; i < steps; i++) {
                var player = game.Player;
                var info = app.Open(new("", Command.Inspect, 5 + x - player.PosX, 4 + y - player.PosY), false);
                if (info.Title != $"Terrain · {x}, {y}" || app.Turn != initial + i)
                    throw new Exception($"Inspection shifted or spent a turn at {info.Title}");
                var next = player.GetStep(new ExtPoint(x, y));
                if (!next.Equals(new ExtPoint(player.PosX + dx, player.PosY + dy)))
                    throw new Exception($"Unexpected open-field step {next} toward {x}, {y}");
                app.Act(4 + dx + 3 * dy);
                if (!app.Ready || app.Turn != initial + i + 1 || !game.Player.Location.Equals(next))
                    throw new Exception($"Movement diverged at {app.Position} on turn {app.Turn}");
                if (i == 1) app.Restore(app.Checkpoint());
            }
            if (app.Position != $"{x}, {y}") throw new Exception($"Wrong destination {app.Position}");
        }
        // Inspection is free. A blocked step costs one turn even when fog hides the wall.
        foreach (bool fog in new[] { false, true }) {
            app.Restore(start);
            app.Act(4);
            var tile = (NWTile)game.Player.CurrentField.GetTile(11, 10);
            tile.Foreground = PlaceID.pid_WallN;
            if (fog) {
                tile.FogID = PlaceID.pid_Fog;
                tile.FogAge = 4;
            }
            var look = new Choice("", Command.Inspect, 6, 4);
            int turn = app.Turn;
            var before = app.Open(look, false).Text;
            if (app.Turn != turn || !tile.HasState(BaseTile.TS_SEEN) ||
                !(fog ? before.Contains("obscured") : before.Contains("wall", StringComparison.OrdinalIgnoreCase)))
                throw new Exception("Unexpected barrier inspection: " + before);
            app.Act(5);
            var after = app.Open(look, false).Text;
            if (app.Position != "10, 10" || app.Turn != turn + 1 || before != after ||
                app.MovementFeedback != (fog ? "East · no movement" : "East · blocked by wall"))
                throw new Exception($"Barrier feedback: {before} → {after}, {app.MovementFeedback} at {app.Position} T{app.Turn}");
        }
        Console.WriteLine("OK  Eight map directions, inspection and mid-route checkpoint");
    }
}
