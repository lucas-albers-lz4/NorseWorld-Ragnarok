using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Mobile;
using NWR.Tests.Integration;
using ZRLib.Core;

internal static class RelocationChecks
{
    public static void Run(string root)
    {
        using var app = new Midgard(root);
        var game = GlobalVars.nwrGame;
        var hero = game.Player;
        var ring = TestWorld.SpawnItem(hero, "Ring_LocusMastery", 1, true);
        ring.State = ItemState.is_Normal;
        if (!app.Perform(new("", Command.Equip, ring.UID)) || !ring.InUse ||
            hero.Effects.FindEffectByID(EffectID.eid_LocusMastery) == null)
            throw new Exception("Locus Mastery not equipped");

        void Relocate(int land)
        {
            var field = game.GetRndFieldByLands(land);
            field.Creatures.Clear();
            field.Items.Clear();
            field.FillBackground(PlaceID.pid_Floor);
            field.FillForeground(PlaceID.pid_Undefined);
            field.GetTile(0, 0).Foreground = PlaceID.pid_WallN; // Exclude the empty point sentinel.
            hero.TransferTo(field.Layer.EntryID, field.Coords.X, field.Coords.Y, 10, 10, StaticData.MapArea, true, false);
            // Exercise one real wait turn without depending on the meal's random trigger.
            hero.AddEffect(EffectID.eid_Relocation, ItemState.is_Normal, EffectAction.ea_EachTurn, 1, "");
            if (land == GlobalVars.Land_Caves) {
                var checkpoint = app.Checkpoint();
                app.Restore(checkpoint);
                if (Environment.GetEnvironmentVariable("MIDGARD_LOCUS_FIXTURE") is string path)
                    File.WriteAllBytes(path, checkpoint);
            }
            int before = app.Turn;
            app.Act(4);
            if (hero.CurrentField.LandID != land || app.Turn != before + 1 ||
                hero.CurrentField.FindCreature(hero.PosX, hero.PosY) != hero)
                throw new Exception("Relocation turn in " + field.LandEntry.Sign);
        }

        Relocate(GlobalVars.Land_Armory);
        if (app.ChoosingLanding || app.Position == "10, 10" || !app.Ready || !app.Perform(new("", Command.Wait)) || app.Turn != 3)
            throw new Exception("Armory relocation must land automatically and leave controls usable");

        Relocate(GlobalVars.Land_Caves);
        int turn = app.Turn;
        if (!app.ChoosingLanding || !app.Ready || app.Position != "10, 10")
            throw new Exception("Missing awake cave destination choice");
        app.Act(5);
        if (app.Perform(new("", Command.Wait)) || app.Perform(new("", Command.Land, -1, 10)) ||
            app.Turn != turn || app.Position != "10, 10" || !app.ChoosingLanding)
            throw new Exception("Unresolved relocation accepted movement, wait or invalid destination");
        try {
            app.Checkpoint();
            throw new Exception("Saved an incomplete relocation");
        } catch (InvalidOperationException) { }

        var rows = app.Open(new("", Command.Menu), false);
        if (rows.Choices.Length != hero.CurrentField.Height ||
            rows.Choices.Any(c => c.Command != Command.LandingRow || !c.OpensPanel))
            throw new Exception("Missing destination rows or save offered during relocation");
        var columns = app.Open(rows.Choices.Single(c => c.Id == 9), false);
        if (columns.Choices.Length != hero.CurrentField.Width ||
            !columns.Choices.Any(c => c.Command == Command.Land && c.Id == 11 && c.Target == 9))
            throw new Exception("Missing coordinate landing");
        // Both clients submit a zero-based viewport tile on tap. Verify the
        // conversion to world coordinates before committing the landing.
        var tap = app.Open(new("", Command.Inspect, 6, 3), false);
        var land = tap.Choices.Single(c => c.Command == Command.Land && c.Id == 11 && c.Target == 9);
        if (land.OpensPanel || !app.Perform(land) || app.ChoosingLanding || app.Turn != turn ||
            app.Position != "11, 9" || hero.CurrentField.FindCreature(11, 9) != hero ||
            hero.CurrentField.FindCreature(10, 10) != null || app.Perform(land))
            throw new Exception("Cave landing must resolve exactly once without another turn");
        app.Restore(app.Checkpoint());
        if (app.ChoosingLanding || !app.Ready || app.Position != "11, 9" || app.Turn != turn)
            throw new Exception("Resolved landing did not survive reload");
        Console.WriteLine("OK  Locus Mastery automatic Armory jump, cave targeting and resolved save");
    }
}
