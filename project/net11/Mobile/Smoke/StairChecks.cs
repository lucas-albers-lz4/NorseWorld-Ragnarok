using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Mobile;

internal static class StairChecks
{
    public static void Run(string root)
    {
        using var app = new Midgard(root);
        var game = GlobalVars.nwrGame;
        Choice? Stairs() => app.Open(new("", Command.Actions), false).Choices.SingleOrDefault(c => c.Command == Command.Stairs);
        if (Stairs() != null) throw new Exception("Offered stairs in the village street");

        // Skip the village walk. These are slot 8's existing paired gates.
        game.Player.TransferTo(GlobalVars.Layer_Midgard, 4, 4, 37, 2, StaticData.MapArea, true, false);
        void Require(int turn, bool underground)
        {
            var hero = game.Player;
            var field = underground ? game.GetField(GlobalVars.Layer_Svartalfheim1, 1, 2)
                                    : game.GetField(GlobalVars.Layer_Midgard, 4, 4);
            var stairs = underground ? PlaceID.pid_StairsUp : PlaceID.pid_StairsDown;
            if (!app.Ready || app.ChoosingLanding || app.Turn != turn ||
                hero.CurrentField != field || app.Position != (underground ? "15, 13" : "37, 2") ||
                field.GetTile(hero.PosX, hero.PosY).ForeBase != stairs)
                throw new Exception($"Unexpected stair landing at turn {app.Turn}, layer {hero.LayerID}, {app.Position}");
        }
        Choice Travel(string label)
        {
            var choice = Stairs();
            if (choice == null || choice.Label != label || choice.OpensPanel || !app.Perform(choice))
                throw new Exception($"Failed to {label}");
            return choice;
        }
        Require(0, false);
        var start = app.Checkpoint();
        if (Environment.GetEnvironmentVariable("MIDGARD_STAIRS_FIXTURE") is string path)
            File.WriteAllBytes(path, start);
        var preview = Stairs() ?? throw new Exception("Missing forest stairs");
        game.TurnState = TurnState.Skip;
        if (Stairs() != null || app.Perform(preview) || app.Turn != 0)
            throw new Exception("Climbed during a forced turn");
        app.Restore(start);
        preview = Stairs() ?? throw new Exception("Missing restored forest stairs");
        game.Player.AddEffect(EffectID.eid_LegsMissing, ItemState.is_Normal, EffectAction.ea_Persistent, 20, "");
        if (Stairs() != null || app.Perform(preview) || app.Turn != 0)
            throw new Exception("Climbed without walking or flying");

        app.Restore(start);
        Require(0, false);
        if (app.Perform(new("Go down", Command.Stairs))) throw new Exception("Forged stair command");
        var down = Travel("Go down");
        if (app.Perform(down)) throw new Exception("Reused descent from the wrong landing");
        Require(1, true);
        app.Restore(app.Checkpoint());
        Require(1, true);
        Travel("Go up");
        if (app.Perform(down)) throw new Exception("Reused descent from a previous turn");
        Require(2, false);
        app.Restore(app.Checkpoint());
        Require(2, false);
        Console.WriteLine("OK  Forest and cave stairs by touch across checkpoint restores");
    }
}
