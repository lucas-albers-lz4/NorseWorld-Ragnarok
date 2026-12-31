using NWR.Effects;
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
        game.Player.AddEffect(EffectID.eid_Blindness, ItemState.is_Normal, EffectAction.ea_Persistent, 5, "");
        if (Options(wand).Length != 0 || app.Perform(stale) || wand.Bonus != 2 || app.Turn != 0)
            throw new Exception("Blind inventory exposed or used a masked tunneling wand");
        app.Restore(start);
        if (app.Perform(stale)) throw new Exception("Accepted a dig choice across reload");
        wand = game.Player.FindItem("Wand_Tunneling");
        var down = Down(wand);
        if (!app.Perform(down) || app.Perform(down) || app.Turn != 1 || wand.Bonus != 1 ||
            app.Position != "36, 2" || game.Player.CurrentField.GetTile(36, 2).ForeBase != PlaceID.pid_HoleDown ||
            game.GetField(GlobalVars.Layer_Svartalfheim1, 1, 0).GetTile(36, 2).ForeBase != PlaceID.pid_HoleUp)
            throw new Exception("Wand did not open both ends in place for one charge and turn");

        // Hold the unseen rat still and replay the same swing. Its alignment
        // must not be inferable from whether the progress count is shown.
        string FirstSwing(bool hostile)
        {
            using var setup = new SeededEngine(103);
            app.Restore(start);
            var hero = game.Player;
            hero.AddEffect(EffectID.eid_TimeStop, ItemState.is_Normal, EffectAction.ea_Persistent, 5, "");
            var rat = TestWorld.PlaceCreatureNearPlayer(game, game.FindDataEntry("Rat").GUID);
            rat.AddEffect(EffectID.eid_Invisibility, ItemState.is_Normal, EffectAction.ea_Persistent, 5, "");
            rat.Alignment = AlignmentEx.GenAlignment(AlignmentEx.am_Mask_Lawful,
                hostile ? AlignmentEx.am_Mask_Evil : AlignmentEx.am_Mask_Good);
            using var roll = new SeededEngine(52);
            if (!app.Perform(Down(hero.FindItem("PickAxe"))) || game.IsDigging || app.Turn != 1 ||
                rat.IsEnemy(hero) != hostile || game.IsCreatureVisible(rat, hero.CurrentField.GetTile(rat.PosX, rat.PosY)))
                throw new Exception("Expected a single swing beside an unseen rat");
            return app.MovementFeedback;
        }
        string peaceful = FirstSwing(false);
        if (!peaceful.EndsWith(" swings left") || FirstSwing(true) != peaceful)
            throw new Exception("Pick progress disclosed an invisible threat");

        app.Restore(start);
        Choice? Resume() => app.Open(new("", Command.Actions), false).Choices.SingleOrDefault(c => c.Command == Command.Dig);
        if (Resume() != null) throw new Exception("Offered digging at an untouched site");
        int total = 0, interruption = 0;
        for (int swing = 1; swing <= 20; swing++) {
            if (swing == 3) {
                // A forced turn must neither finish a swing nor discard the first two.
                var paused = Down(game.Player.FindItem("PickAxe"));
                var potion = TestWorld.SpawnItem(game.Player, "Potion_Paralysis", 1, true);
                potion.State = ItemState.is_Normal;
                var entry = app.Open(new("", Command.Inventory), false).Choices.Single(c => c.Id == potion.UID);
                var drink = app.Open(entry, false).Choices.Single(c => c.Command == Command.Use);
                int before = app.Turn;
                if (!app.Perform(drink) || !app.ForcedTurnPending || game.IsDigging || app.Perform(paused))
                    throw new Exception("Paralysis did not interrupt digging");
                app.Restore(app.Checkpoint());
                int remaining = game.Player.Effects.FindEffectByID(EffectID.eid_Paralysis)?.Duration ?? 0;
                if (!app.ForcedTurnPending || remaining is < 2 or > 8)
                    throw new Exception("Restored the pick job without paralysis");
                var tool = game.Player.FindItem("PickAxe");
                for (int i = 0; i < 10 && app.ForcedTurnPending; i++) {
                    if (Options(tool).Length != 0 || Resume() != null || game.IsDigging)
                        throw new Exception("Offered or continued digging during forced turns");
                    app.AdvanceForcedTurn();
                }
                interruption = app.Turn - before;
                // Drinking and the last wake-up step each cost a turn.
                if (!app.Ready || interruption != remaining + 2 || app.Perform(paused))
                    throw new Exception("Replayed a swing after waking");
            }
            if (swing == 10) app.Restore(app.Checkpoint());
            var dig = swing == 1 ? Down(game.Player.FindItem("PickAxe")) :
                Resume() ?? throw new Exception("Missing action for paused work");
            if (swing > 1 && (dig.Label != "Continue digging down" || dig.Id != game.Player.FindItem("PickAxe").UID))
                throw new Exception("Wrong tool or direction for paused work");
            if (!app.Perform(dig) || game.IsDigging || !app.Ready ||
                app.Turn != swing + interruption || app.Position != "36, 2")
                throw new Exception($"Pick swing {swing} did not pause after one turn");
            if (swing == 1) total = 1 + int.Parse(app.MovementFeedback.Split(' ')[0]);
            if (app.Perform(dig)) throw new Exception("Replayed a pick swing");
            if (game.Player.CurrentField.GetTile(36, 2).ForeBase == PlaceID.pid_HoleDown) {
                if (Resume() != null || swing < 10 || swing != total) throw new Exception("Pick effort changed after reload");
                Console.WriteLine($"OK  Vertical wand, stale aim and {swing} pick swings across paralysis and reload");
                return;
            }
        }
        throw new Exception("Pick lost progress across reload");
    }
}
