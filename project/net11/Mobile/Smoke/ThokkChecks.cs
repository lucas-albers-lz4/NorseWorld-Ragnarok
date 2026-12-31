using NWR.Game;
using NWR.Game.Types;
using NWR.Mobile;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

// Like ThokkRouteTests, use complete map and NPC knowledge to choose each
// direction. Only the same actions available to both touch clients advance play.
internal static class ThokkChecks
{
    public static void Run(string root)
    {
        using var seed = new SeededEngine(57);
        using var app = new Midgard(root);
        var touch = new TouchRoute(app);
        var game = GlobalVars.nwrGame;
        var hero = game.Player;
        const string sign = "Ring_SoulTrapping";
        var home = hero.CurrentField.GetLayerTileCoords(hero.Location);
        var thokk = game.FindCreature(GlobalVars.cid_Thokk);
        touch.At(GlobalVars.Land_Village, 0, "33, 11");
        if (hero.Entry.Sign != "Viking" || !hero.FindItem("Mace").InUse || !hero.FindItem("LeatherArmor").InUse ||
            !hero.FindItem(sign).InUse || hero.FindItem(sign).Bonus != 0 ||
            thokk.CurrentField != game.GetField(GlobalVars.Layer_Midgard, 4, 4))
            throw new Exception("Expected the slot 8 Viking and original Thokk");

        void Step(int dir) => touch.Move(dir == Directions.DtNone ? 4 :
            4 + Directions.Data[dir].DX + 3 * Directions.Data[dir].DY);

        int attacks = 0;
        while (thokk.State == CreatureState.Alive) {
            if (app.Turn >= 350) throw new Exception($"Could not defeat Thokk by turn {app.Turn}, attacks={attacks}");
            if (hero.CurrentField == thokk.CurrentField && hero.IsNear(thokk.Location)) {
                attacks++;
                if (attacks == 1 && Environment.GetEnvironmentVariable("MIDGARD_MELEE_FIXTURE") is string before)
                    File.WriteAllBytes(before, app.Checkpoint());
                var actions = app.Open(new("", Command.Actions), false);
                var targets = app.Open(actions.Choices.Single(c => c.Command == Command.Melee), false);
                var target = targets.Choices.Single(c => c.Id == thokk.UID);
                var strike = app.Open(target, false).Choices.Single(c => c.Command == Command.Attack);
                if (attacks == 1) Console.WriteLine($"Turn {app.Turn} at {app.Position}, {target.Label} → {strike.Label}");
                touch.Commit(strike);
            } else {
                var goal = thokk.CurrentField.GetLayerTileCoords(thokk.Location);
                Step(FieldPlay.StepTowards(hero, goal,
                    (x, y) => Math.Abs(x - goal.X) <= 1 && Math.Abs(y - goal.Y) <= 1 ? 0 : -1, askPassage: true));
            }
        }
        if (thokk.State != CreatureState.Dead || thokk.LastAttacker != hero)
            throw new Exception("The Viking did not defeat Thokk");
        int won = app.Turn;
        void Protected()
        {
            var ring = hero.FindItem(sign);
            if (!app.Ready || app.Turn != won || !game.ThokkRemovalPending ||
                app.Message != BaseLocale.GetStr(RS.rs_ThokkCaptured) || ring.Bonus != GlobalVars.cid_Thokk || !ring.InUse)
                throw new Exception("Thokk's protected prompt was lost");
        }
        Protected();
        var captured = app.Checkpoint();
        if (Environment.GetEnvironmentVariable("MIDGARD_THOKK_FIXTURE") is string after)
            File.WriteAllBytes(after, captured);
        app.Restore(captured);
        hero = game.Player;
        Protected();
        // Looking around and opening the pack must not use the protected action.
        var menu = app.Open(new("", Command.Actions), false);
        var map = app.Open(menu.Choices.Single(c => c.Command == Command.InspectMap), false);
        var info = app.Open(map.Choices.Single(c => c.Id == 5 && c.Target == 4), false);
        if (info.Title != "Terrain · " + app.Position) throw new Exception("Missing terrain inspection");
        var remove = touch.Option(sign, Command.Remove);
        Protected();
        touch.Commit(remove);
        if (game.ThokkRemovalPending || hero.FindItem(sign).InUse || hero.FindItem(sign).Bonus != GlobalVars.cid_Thokk)
            throw new Exception("Ring removal lost Thokk");
        while (!hero.CurrentField.GetLayerTileCoords(hero.Location).Equals(home)) {
            if (app.Turn - won > 600) throw new Exception("Thokk return stalled at " + app.Position);
            Step(FieldPlay.StepTowards(hero, home, askPassage: true));
        }
        int back = app.Turn;
        app.Restore(app.Checkpoint());
        hero = game.Player;
        touch.At(GlobalVars.Land_Village, back, "33, 11");
        var packed = hero.FindItem(sign);
        int count = 0;
        for (int i = 0; i < hero.Items.Count; i++)
            if (hero.Items[i].Entry.Sign == sign) count += hero.Items[i].Count;
        if (count != 1 || packed.Owner != hero || packed.InUse || packed.Bonus != GlobalVars.cid_Thokk ||
            game.ThokkRemovalPending || game.FindCreature(GlobalVars.cid_Balder) != null)
            throw new Exception("Expected one packed ring holding Thokk at home");
        Console.WriteLine($"OK  Captured Thokk on turn {won}, removed ring after reload, home on turn {back}");
    }
}
