using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Mobile;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;
using ZRLib.Map;

internal static class ConjurerChecks
{
    public static void Run(string root, byte[] start)
    {
        using var seed = new SeededEngine(71);
        using var app = new Midgard(root, start);
        var touch = new TouchRoute(app);
        var game = GlobalVars.nwrGame;
        var hero = game.Player;
        var book = Midgard.Toolbar.Single(c => c.Command == Command.Spells);
        Choice? Offer() => app.Open(book, false).Choices.SingleOrDefault(c =>
            c.Command == Command.Aim && c.Id == (int)EffectID.eid_IllusorySelf);

        void Check(int skill, int mp, int max)
        {
            if (hero.GetSkill(SkillID.Sk_Spellcasting) != skill || hero.MPCur != mp || hero.MPMax != max ||
                (Offer() != null) != (skill >= 3 && mp >= 6))
                throw new Exception($"Unexpected spellbook on turn {app.Turn}, {app.Health}");
        }

        void Use(string sign, Command command)
        {
            var item = (Item)hero.CurrentField.Items.FindByCLSID(game.FindDataEntry(sign).GUID)
                ?? throw new Exception("Missing fortress supply " + sign);
            touch.Walk(item.Location);
            touch.Commit(touch.Ground().Choices.Single(c => c.Command == Command.PickUp && c.Id == item.UID));
            // A Conjurer can start with a spare Knowledge scroll. Select the actual pickup.
            var pack = app.Open(new("", Command.Inventory), false);
            var entry = pack.Choices.Single(c => c.Command == Command.Item && c.Id == item.UID);
            var use = app.Open(entry, false).Choices.Single(c => c.Command == command);
            if (command == Command.Read) {
                using var lesson = new SeededEngine(52);
                touch.Commit(use);
            } else touch.Commit(use);
            if (hero.Items.IndexOf(item) >= 0) throw new Exception("Did not consume " + sign);
        }

        if (app.Turn != 0 || hero.Entry.Sign != "Conjurer") throw new Exception("Expected a new Conjurer");
        var spare = hero.FindItem("Scroll_Knowledge") ?? throw new Exception("Missing starting Knowledge scroll");
        Check(1, 5, 5);
        touch.ReachFortress();
        if (hero.LayerID != GlobalVars.Layer_GodsFortress) throw new Exception("Missed Gods Fortress");
        using var route = new SeededEngine(69);
        for (int skill = 2; skill <= 3; skill++) {
            Use("Scroll_Knowledge", Command.Read);
            Check(skill, 5, 5);
            if (hero.FindItem("Scroll_Knowledge") != spare) throw new Exception("Used the starting scroll");
        }
        Use("Potion_RaiseMagic", Command.Use);
        Check(3, 5, 6);
        Use("Potion_RestoreMagic", Command.Use);
        Check(3, 6, 6);
        int turn = app.Turn;
        var ready = app.Checkpoint();
        if (Environment.GetEnvironmentVariable("MIDGARD_ILLUSION_FIXTURE") is string beforeCast)
            File.WriteAllBytes(beforeCast, ready);
        app.Restore(ready);
        hero = game.Player;
        Check(3, 6, 6);
        var creatures = hero.CurrentField.Creatures;
        int before = creatures.Count;
        var cast = app.Open(Offer()!, false).Choices.Single(c => c.Command == Command.Cast);
        if (app.Turn != turn || hero.MPCur != 6) throw new Exception("Aiming spent a turn or magic");
        touch.Commit(cast);
        Check(3, 0, 6);
        if (creatures.Count != before + 1 || !creatures[before].Illusion || creatures[before].CLSID != hero.CLSID ||
            hero.FindItem("Scroll_Knowledge")?.Owner != hero || app.Perform(cast))
            throw new Exception("Expected one Conjurer illusion and the spare Knowledge scroll");
        if (creatures[before].Effects.FindEffectByID(EffectID.eid_Invisibility) != null)
            throw new Exception("The unequipped illusion kept an invisibility effect from generated gear");
        foreach (var part in creatures[before].Body.Parts)
            if (part.Item != null) throw new Exception("An illusion has an equipped item");
        var tile = creatures[before].Location;
        app.Restore(app.Checkpoint());
        hero = game.Player;
        Check(3, 0, 6);
        if (app.Turn != turn + 1 || hero.CurrentField.Creatures.Count != before + 1 ||
            hero.CurrentField.FindCreature(tile.X, tile.Y) is not NWCreature { Illusion: true } clone ||
            clone.CLSID != hero.CLSID || hero.FindItem("Scroll_Knowledge")?.Owner != hero)
            throw new Exception("Lost the Conjurer illusion or spare scroll on reload");
        if (Environment.GetEnvironmentVariable("MIDGARD_LESSONS_RESULT") is string path) {
            var expected = File.ReadAllText(path);
            var actual = $"{app.Turn} {hero.Money}";
            if (actual != expected) throw new Exception($"Illusory Self turn and gold differ. Engine {expected}, touch {actual}");
        }
        Console.WriteLine($"OK  Illusory Self on turn {app.Turn}, {hero.Money} gold, {app.Health}");

        // Waiting reveals all directions even if the last move faced east.
        touch.Move(4);
        var field = hero.CurrentField;
        var spot = clone.Location;
        var visible = field.GetTile(spot.X, spot.Y);
        if (!visible.HasState(BaseTile.TS_SEEN) || !game.IsCreatureVisible(clone, visible))
            throw new Exception("Expected to see the illusion after waiting");
        app.Restore(app.Checkpoint());
        field = game.Player.CurrentField;
        var restored = field.GetTile(spot.X, spot.Y);
        if (!restored.HasState(BaseTile.TS_SEEN) || field.FindCreature(spot.X, spot.Y) is not NWCreature { Illusion: true } copy ||
            !game.IsCreatureVisible(copy, restored))
            throw new Exception($"Reload after waiting lost sight of the illusion at {spot}");
    }
}
