using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Mobile;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

internal static class DiggingChecks
{
    public static void Run(string root)
    {
        using var seed = new SeededEngine(52);
        using var app = new Midgard(root);
        var game = GlobalVars.nwrGame;
        // Supply the tools and a clear site on adjoining levels.
        var forest = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
        var cave = game.GetField(GlobalVars.Layer_Svartalfheim1, 1, 0);
        TestWorld.ClearCreatures(forest);
        forest.GetTile(36, 2).Background = PlaceID.pid_Grass;
        cave.GetTile(36, 2).Background = PlaceID.pid_CaveFloor;
        forest.GetTile(36, 2).Foreground = cave.GetTile(36, 2).Foreground = PlaceID.pid_Undefined;
        game.Player.TransferTo(GlobalVars.Layer_Midgard, 4, 4, 36, 2, StaticData.MapArea, true, false);
        var pick = TestWorld.SpawnItem(game.Player, "PickAxe", 1, true);
        var wand = TestWorld.SpawnItem(game.Player, "Wand_Tunneling", 1, false);
        pick.State = wand.State = ItemState.is_Normal;
        wand.Bonus = 2;

        Choice[] Options(Item item)
        {
            var pack = app.Open(new("", Command.Inventory), false);
            var entry = pack.Choices.Single(c => c.Command == Command.Item && c.Id == item.UID);
            return app.Open(entry, false).Choices.Where(c => c.Command == Command.Dig).ToArray();
        }
        Choice Down(Item item) => Options(item).Single(c => c.Label == "Dig down");
        if (Options(wand).Length != 0) throw new Exception("Revealed an unknown wand");
        wand.Identified = true;
        var stale = Down(wand);
        wand.Bonus = 0;
        if (Options(wand).Length != 0 || app.Perform(stale)) throw new Exception("Used an empty wand");
        wand.Bonus = 2;
        if (app.Perform(new("", Command.Dig, wand.UID, stale.Target)) ||
            app.Perform(stale with { Target = -1 }) ||
            app.Perform(Options(wand).Single(c => c.Label == "Dig up")) ||
            app.Perform(Options(pick).Single(c => c.Label == "Dig up")) ||
            app.Turn != 0 || wand.Bonus != 2 || !app.Ready || game.IsDigging)
            throw new Exception("Invalid or sealed direction spent time or charges");

        var start = app.Checkpoint();
        if (Environment.GetEnvironmentVariable("MIDGARD_DIG_FIXTURE") is string path)
            File.WriteAllBytes(path, start);
        app.Restore(start);
        if (app.Perform(stale)) throw new Exception("Accepted a dig choice across reload");
        wand = game.Player.FindItem("Wand_Tunneling");
        var down = Down(wand);
        if (!app.Perform(down) || app.Perform(down) || app.Turn != 1 || wand.Bonus != 1 ||
            app.Position != "36, 2" || game.Player.CurrentField.GetTile(36, 2).ForeBase != PlaceID.pid_HoleDown ||
            game.GetField(GlobalVars.Layer_Svartalfheim1, 1, 0).GetTile(36, 2).ForeBase != PlaceID.pid_HoleUp)
            throw new Exception("Wand did not open both ends in place for one charge and turn");

        app.Restore(start);
        int total = 0;
        for (int swing = 1; swing <= 20; swing++) {
            if (swing == 10) app.Restore(app.Checkpoint());
            var dig = Down(game.Player.FindItem("PickAxe"));
            if (!app.Perform(dig) || game.IsDigging || !app.Ready ||
                app.Turn != swing || app.Position != "36, 2")
                throw new Exception($"Pick swing {swing} did not pause after one turn");
            if (swing == 1) total = 1 + int.Parse(app.MovementFeedback.Split(' ')[0]);
            if (app.Perform(dig)) throw new Exception("Replayed a pick swing");
            if (game.Player.CurrentField.GetTile(36, 2).ForeBase == PlaceID.pid_HoleDown) {
                if (swing < 10 || swing != total) throw new Exception("Pick effort changed after reload");
                Console.WriteLine($"OK  Vertical wand, sealed direction, stale aim and {swing} pick swings across reload");
                return;
            }
        }
        throw new Exception("Pick lost progress across reload");
    }
}
