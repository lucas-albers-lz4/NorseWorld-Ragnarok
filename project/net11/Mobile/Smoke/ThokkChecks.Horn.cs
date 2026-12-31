using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Quests;
using NWR.Game.Types;
using NWR.Items;
using NWR.Mobile;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

internal sealed partial class ThokkChecks
{
    void Stairs() => touch.Commit(app.Open(new("", Command.Actions), false)
        .Choices.Single(c => c.Command == Command.Stairs));

    Item RetrieveHorn()
    {
        using (new SeededEngine(43)) Play(GlobalVars.Land_GodsFortress);
        Walk(37, 5);
        Walk(60, 5);
        var wand = TakeOne("Wand_Death", 65, 16);
        if (wand.Bonus != 9) throw new Exception("Unexpected Death wand charges");
        using (new SeededEngine(123)) Play(GlobalVars.Land_Forest);
        var gate = game.MimerWellEntrance;
        var realm = game.GetField(GlobalVars.Layer_Midgard, 5, 2);
        var destination = realm.GetLayerTileCoords(gate.Location);
        int start = app.Turn;
        while (!hero.CurrentField.GetLayerTileCoords(hero.Location).Equals(destination)) {
            if (app.Turn - start >= 190) throw new Exception("No route to Mimer's Well");
            Step(FieldPlay.StepTowards(hero, destination, askPassage: true));
        }
        Stairs();
        var aspenth = game.FindCreature(GlobalVars.cid_Aspenth);
        if (hero.CurrentField != aspenth.CurrentField || hero.LayerID != GlobalVars.Layer_MimerWell ||
            hero.GetAbility(AbilityID.Ab_Levitation) != 1 || hero.GetAbility(AbilityID.Ab_Swimming) != 0 || hero.Sail)
            throw new Exception("Expected to levitate in Mimer's Well");
        var horn = aspenth.FindItem("Gjall");

        // Aspenth swims into a clear lane two tiles south of this landing.
        touch.Move(4, 6);
        if (!hero.Location.Equals(42, 7) || !aspenth.Location.Equals(42, 9) || !hero.CheckVisible(aspenth))
            throw new Exception("Aspenth outside the firing lane");
        var compass = app.Open(touch.Option("Wand_Death", Command.AimDeath), false);
        touch.Commit(compass.Choices.Single(c => c.Command == Command.FireDeath && c.Id == wand.UID && c.Target == 7));
        if (wand.Bonus != 8 || aspenth.State != CreatureState.Dead || aspenth.LastAttacker != hero ||
            horn.Owner != hero.CurrentField) throw new Exception("Aspenth did not drop Gjall");
        Take("Gjall", horn.PosX, horn.PosY, horn);
        if (game.IsRagnarok)
            throw new Exception("Expected to carry Gjall before Ragnarök");
        Console.WriteLine($"Collected Gjall on turn {app.Turn}");
        Stairs();
        if (hero.CurrentField != realm || !gate.Location.Equals(hero.Location))
            throw new Exception("Did not return to Mimer's Well entrance");
        return horn;
    }

    void DeliverHorn()
    {
        using var route = new SeededEngine(58);
        var horn = RetrieveHorn();
        using (new SeededEngine(43)) Play(GlobalVars.Land_GodsFortress);
        Walk(37, 5);
        Walk(60, 5);
        var wish = TakeOne("Wand_Wishing", 66, 16);
        if (hero.FindItem("Ring_Ashes") != null || wish.Bonus != 4) throw new Exception("Unexpected fortress supplies");
        Wish(wish, "ring of ashes");
        touch.Commit(touch.Option("Ring_Insulation", Command.Remove));
        touch.Commit(touch.Option("Ring_Ashes", Command.Equip));
        if (hero.HasAffect(EffectID.eid_Fire)) throw new Exception("Missing Bifrost fire protection");

        using (new SeededEngine(43)) Play(GlobalVars.Land_Village);
        var heimdall = game.FindCreature(GlobalVars.cid_Heimdall);
        var bridge = heimdall.CurrentField;
        int start = app.Turn;
        while (!game.IsRagnarok) {
            if (app.Turn - start >= 160) throw new Exception("Failed to reach Heimdall");
            var goal = heimdall.CurrentField.GetLayerTileCoords(heimdall.Location);
            int dir = FieldPlay.StepTowards(hero, goal,
                (x, y) => Math.Abs(x - goal.X) <= 1 && Math.Abs(y - goal.Y) <= 1 ? 0 : -1, askPassage: true);
            if (dir == Directions.DtPlace) touch.Move(4);
            else Step(dir);
        }
        if (horn.Owner != heimdall || hero.CurrentField != bridge || heimdall.CurrentField.LandID != GlobalVars.Land_Vigrid)
            throw new Exception("Heimdall did not take Gjall to Vigrid");
        int delivered = app.Turn;
        Console.WriteLine($"Heimdall accepted Gjall on turn {delivered}");
        app.Restore(app.Checkpoint());
        CheckBattle(delivered);
        var path = Environment.GetEnvironmentVariable("MIDGARD_EARNED_VICTORY_FIXTURE");
        byte[]? previous = null;
        while (!game.RagnarokOutcomeReported && app.Turn - delivered < 100) {
            if (path != null) previous = app.Checkpoint();
            touch.Move(4);
        }
        CheckVictory(app.Turn);
        if (path != null && previous != null) File.WriteAllBytes(path, previous);
    }

    void CheckBattle(int delivered)
    {
        int wishes = Enumerable.Range(0, hero.Items.Count).Select(i => hero.Items[i])
            .Where(item => item.Entry.Sign == "Wand_Wishing").Sum(item => item.Bonus);
        if (!app.Ready || app.Turn != delivered || !game.IsRagnarok || game.RagnarokOutcomeReported ||
            hero.Money != 1090 || hero.FindItem("Ring_Ashes")?.InUse != true || wishes != 3 ||
            hero.FindItem("Wand_Death")?.Bonus != 8 || game.QuestsCount != 6 ||
            game.FindCreature(GlobalVars.cid_Balder) == null) throw new Exception("Lost battle state on reload");
        foreach (var (sign, recipient) in new[] {
            ("Ring_SoulTrapping", GlobalVars.cid_Hela), ("Mimming", GlobalVars.cid_Freyr),
            ("DwarvenArm", GlobalVars.cid_Tyr), ("Mjollnir", GlobalVars.cid_Thor),
            ("Gungnir", GlobalVars.cid_Odin), ("Gjall", GlobalVars.cid_Heimdall) }) {
            var god = game.FindCreature(recipient);
            var item = Enumerable.Range(0, god.Items.Count).Select(i => god.Items[i]).Single(i => i.Entry.Sign == sign);
            var quest = Enumerable.Range(0, game.QuestsCount).Select(game.GetQuest).OfType<MainQuest>()
                .Single(q => q.ArtefactID == item.CLSID);
            if (item.Count != 1 || item.Owner != god || hero.FindItem(sign) != null ||
                (sign == "Ring_SoulTrapping" && item.Bonus != GlobalVars.cid_Thokk) ||
                game.CheckQuestItem(item.CLSID, recipient) != QuestItemState.Completed ||
                quest.Stage != QuestItemState.Completed || !quest.IsComplete || quest.DeityID != recipient)
                throw new Exception("Lost delivery of " + sign);
        }
    }

    void CheckVictory(int won)
    {
        string victory = "Victory · " + BaseLocale.GetStr(RS.rs_RagnarokVictory);
        if (!app.Ready || app.Turn != won || !game.RagnarokOutcomeReported || app.Message != victory ||
            !app.Open(new("", Command.Character), false).Text.Contains(victory))
            throw new Exception("Expected visible victory, got " + app.Message);
        foreach (int id in new[] { GlobalVars.cid_Jormungand, GlobalVars.cid_Garm, GlobalVars.cid_Loki,
            GlobalVars.cid_Surtr, GlobalVars.cid_Fenrir })
            if (game.GetVolatileState(id) != VolatileState.Destroyed) throw new Exception("Surviving attacker " + id);
    }
}
