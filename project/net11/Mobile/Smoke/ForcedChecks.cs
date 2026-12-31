using NWR.Effects;
using NWR.Game;
using ZRLib.Core;
using NWR.Game.Types;
using NWR.Mobile;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

internal static class ForcedChecks
{
    public static async Task Run(string root)
    {
        using var app = new Midgard(root);
        var game = GlobalVars.nwrGame;
        var start = app.Checkpoint();

        // Enter paralysis through the same inventory choice as a touch client.
        var potion = TestWorld.SpawnItem(game.Player, "Potion_Paralysis", 1, true);
        potion.State = ItemState.is_Normal;
        var item = app.Open(new("", Command.Inventory), false).Choices.Single(c => c.Id == potion.UID);
        var drink = app.Open(item, false).Choices.Single(c => c.Command == Command.Use);
        if (!app.Perform(drink) || game.Player.FindItem("Potion_Paralysis") != null)
            throw new Exception("Paralysis potion was not consumed");
        int remaining = game.Player.Effects.FindEffectByID(EffectID.eid_Paralysis)?.Duration ?? 0;
        if (remaining is < 2 or > 8) throw new Exception($"Expected one tick of a 3–9 turn potion, got {remaining} left");
        app.Restore(app.Checkpoint());
        CheckBlocked(EffectID.eid_Paralysis, 1, remaining);
        Finish(remaining);

        // The Sleep wand has no touch targeting yet. Aim it directly at the
        // hero and shorten the original roll for a repeatable turn-zero save.
        app.Restore(start);
        var hero = game.Player;
        var wand = TestWorld.SpawnItem(hero, "Wand_Sleep", 1, true);
        wand.State = ItemState.is_Normal;
        wand.Bonus = 2;
        var ext = new EffectExt();
        ext.SetParam(EffectParams.ep_Creature, hero);
        hero.UseItem(wand, ext);
        var sleep = hero.Effects.FindEffectByID(EffectID.eid_Sleep);
        if (wand.Bonus != 1 || sleep == null || sleep.Duration is < 5 or > 25 || game.TurnState != TurnState.Skip)
            throw new Exception("Self-targeted Sleep did not start forced turns");
        sleep.Duration = 3;
        var checkpoint = app.Checkpoint();
        app.Restore(checkpoint);
        CheckBlocked(EffectID.eid_Sleep, 0, 3);
        if (Environment.GetEnvironmentVariable("MIDGARD_SLEEP_FIXTURE") is string path)
            File.WriteAllBytes(path, checkpoint);
        // Engine reference: Skip on turns 1 and 2, Done on waking at 3,
        // then Wait at 4, still at 33, 11 with 30 HP.
        int frames = 0;
        if (await app.ResolveForcedTurnsAsync(() => frames++, () => frames == 2) ||
            app.Turn != 1 || !app.ForcedTurnPending)
            throw new Exception("Interrupted sleep continued after cancellation");
        app.Restore(checkpoint);
        frames = 0;
        if (!await app.ResolveForcedTurnsAsync(() => {
            if (frames++ >= 4 || app.Perform(new("", Command.Wait)))
                throw new Exception("Gameplay input during forced sleep");
        }, () => false) || frames != 4 || app.Turn != 4 || !app.Ready || app.Position != "33, 11")
            throw new Exception("Sleep did not resume from the last complete checkpoint");
        app.Restore(app.Checkpoint());
        if (!app.Ready || app.Turn != 4) throw new Exception("Wake-up did not persist");
        hero.UseEffect(EffectID.eid_Insanity, null, InvokeMode.im_ItSelf, null);
        hero.Effects.FindEffectByID(EffectID.eid_Prowling).Duration = 3;
        frames = 0;
        if (!await app.ResolveForcedTurnsAsync(() => frames++, () => frames > 4) ||
            frames != 4 || hero.Prowling || !app.Ready) throw new Exception("Insanity did not return control");
        app.Restore(app.Checkpoint());
        Console.WriteLine("OK  Forced turns persist through paralysis and sleep reloads");
        app.Restore(start);
        CheckBridge(app);

        void Finish(int ticks)
        {
            string recovered = BaseLocale.GetStr(RS.rs_YouCanMoveAgain);
            var journal = new Choice("", Command.Journal);
            int before = app.Turn;
            for (int i = 0; i < ticks; i++) {
                if (!app.ForcedTurnPending || game.TurnState != TurnState.Skip)
                    throw new Exception("Missing forced tick");
                app.AdvanceForcedTurn();
            }
            if (app.Open(journal, false).Text.Contains(recovered))
                throw new Exception("Recovery announced before the final automatic step");
            if (app.Ready || !app.ForcedTurnPending || game.TurnState != TurnState.Done)
                throw new Exception("Missing wake-up step");
            app.AdvanceForcedTurn();
            app.AdvanceForcedTurn(); // Idle polling must not spend another turn.
            if (app.Message != recovered || app.Open(journal, false).Text.Split(recovered).Length != 2)
                throw new Exception("Expected one recovery notice in the journal");
            if (!app.Ready || app.Turn != before + ticks + 1 || app.Position != "33, 11")
                throw new Exception("Wake-up timing differs from desktop");
        }

        void CheckBlocked(EffectID id, int turn, int ticks)
        {
            app.Act(3);
            if (app.Perform(new("", Command.Wait)) || app.Ready || app.Dead || game.TurnState != TurnState.Skip ||
                app.Turn != turn || app.Position != "33, 11" || game.Player.Effects.FindEffectByID(id)?.Duration != ticks)
                throw new Exception($"{id} allowed input or lost its timer on reload");
        }
    }

    static void CheckBridge(Midgard app)
    {
        using var seed = new SeededEngine(4);
        var hero = GlobalVars.nwrGame.Player;
        // Skip the journey to the fortress. Keep the original bridge and gap.
        hero.TransferTo(GlobalVars.Layer_GodsFortress, 0, 0, 60, 8, StaticData.MapArea, true, false);
        if (hero.HasMovement(Movements.mkFly) || hero.CurrentField.GetTile(59, 9).BackBase != PlaceID.pid_Space)
            throw new Exception("Expected a grounded Viking beside open space");
        var bridge = app.Checkpoint();
        hero.UseEffect(EffectID.eid_Insanity, null, InvokeMode.im_ItSelf, null);
        app.Act(6); // Southwest is blocked while the game controls the hero.
        if (!app.ForcedTurnPending || app.Turn != 0 || app.Position != "60, 8")
            throw new Exception("Accepted manual input during Insanity");
        app.AdvanceForcedTurn();
        if (app.Turn != 1 || !app.ForcedTurnPending || app.Dead || app.Position != "60, 9")
            throw new Exception($"Expected an automatic step along the bridge, got {app.Position} on turn {app.Turn}");

        app.Restore(bridge);
        app.Act(6);
        if (!app.Dead || app.ForcedTurnPending || app.Position != "59, 9" ||
            !app.Open(new("", Command.Journal), false).Text.Contains(BaseLocale.GetStr(RS.rs_YouFallIntoSpace)))
            throw new Exception("Manual southwest step did not fall into space");
        Console.WriteLine("OK  Insanity takes the fortress bridge and manual movement can still fall");
    }
}
