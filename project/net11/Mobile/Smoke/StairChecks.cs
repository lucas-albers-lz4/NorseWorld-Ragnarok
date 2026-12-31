using NWR.Tests.Integration;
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
        CheckHoles(app);
        Console.WriteLine("OK  Forest and cave stairs by touch across checkpoint restores");
    }

    static void CheckHoles(Midgard app)
    {
        var game = GlobalVars.nwrGame;
        var hero = game.Player;
        var top = hero.CurrentField;
        var bottom = game.GetField(GlobalVars.Layer_Svartalfheim1, 1, 2);
        // Replace this fixture's stairs with a two-ended shaft at the same landings.
        top.AddGate(PlaceID.pid_HoleDown, 37, 2, bottom.Layer.EntryID, bottom.Coords, new BSLib.ExtPoint(15, 13));
        bottom.AddGate(PlaceID.pid_HoleUp, 15, 13, top.Layer.EntryID, top.Coords, new BSLib.ExtPoint(37, 2));
        var rope = TestWorld.SpawnItem(hero, "LazlulRope", 1, true);
        var bag = TestWorld.SpawnItem(hero, "RedBag", 1, true);
        if (!hero.PutInBag(bag, rope)) throw new Exception("Bag the rope");
        var start = app.Checkpoint();
        Choice Passage() => app.Open(new("", Command.Actions), false).Choices
            .Single(c => c.Command is Command.HoleWarning or Command.Stairs);
        Choice Warn()
        {
            var down = Passage();
            if (!down.OpensPanel || app.Perform(down)) throw new Exception("Missing descent prompt");
            var panel = app.Open(down, false);
            if (!panel.Text.Contains("cannot climb back")) throw new Exception("Missing rope warning");
            return panel.Choices.Single();
        }
        int turn = app.Turn;
        var cancelled = Warn();
        var accepted = Warn();
        if (app.Perform(cancelled) || app.Turn != turn || !app.Perform(accepted) || app.Turn != turn + 1 ||
            hero.CurrentField != bottom || app.Perform(accepted)) throw new Exception("One-way descent");
        var up = Passage();
        if (!up.OpensPanel || app.Open(up, false).Choices.Length != 0 || app.Perform(up) || app.Turn != turn + 1)
            throw new Exception("Climbed with packed rope");
        if (!hero.TakeFromBag(bag, rope) || !app.Perform(Passage()) || hero.CurrentField != top)
            throw new Exception("Climb with loose rope");
        var direct = Passage();
        app.Restore(app.Checkpoint());
        if (app.Perform(direct) || !app.Perform(Passage()) || app.Turn != turn + 3)
            throw new Exception("Shaft reload and direct descent");
        app.Restore(start);
        if (app.Perform(accepted) || !Passage().OpensPanel) throw new Exception("Stale descent after restore");
        Console.WriteLine("OK  Shaft warning, cancellation, bagged and loose rope, reload");
    }
}
