using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Mobile;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

internal static class IdentifyChecks
{
    public static void Run(string root)
    {
        using var seed = new SeededEngine(57);
        using var app = new Midgard(root);
        var touch = new TouchRoute(app);
        var hero = GlobalVars.nwrGame.Player;
        const string source = "Scroll_Identification", target = "Wand_Wishing", other = "Potion_Phasing";
        var scroll = TestWorld.SpawnItem(hero, source, 1, true);
        var wand = TestWorld.SpawnItem(hero, target, 1, false);
        var potion = TestWorld.SpawnItem(hero, other, 1, false);
        scroll.State = wand.State = potion.State = ItemState.is_Normal;
        wand.Bonus = 2;
        var start = app.Checkpoint();
        if (Environment.GetEnvironmentVariable("MIDGARD_IDENTIFY_FIXTURE") is string path)
            File.WriteAllBytes(path, start);

        Choice Aim()
        {
            var read = touch.Option(source, Command.AimItemScroll);
            var panel = app.Open(read, false);
            var item = hero.FindItem(target);
            var choice = panel.Choices.Single(c => c.Target == item.UID);
            if (panel.Title != hero.FindItem(source).GetName(false) ||
                panel.Choices.Any(c => c.Target == read.Id) || choice.Label != item.GetName(false) ||
                (!item.Identified && choice.Label.Contains(item.Entry.Name, StringComparison.OrdinalIgnoreCase)))
                throw new Exception("Identification revealed a masked name or offered itself");
            return choice;
        }

        var entry = app.Open(new("", Command.Inventory), false).Choices.Single(c => c.Id == wand.UID);
        if (app.Open(entry, false).Choices.Any(c => c.Command == Command.EnterWish))
            throw new Exception("Wish available before identification");
        var cancel = Aim();
        app.Open(new("", Command.Inventory), false);
        if (app.Perform(cancel) || app.Turn != 0 || wand.Identified || hero.FindItem(source) != scroll)
            throw new Exception("Closing Identification spent an action");
        var stale = Aim();
        hero.DropItem(wand);
        if (app.Perform(stale) || app.Turn != 0) throw new Exception("Identified a dropped item");
        app.Restore(start);
        stale = Aim();
        app.Restore(start);
        if (app.Perform(stale)) throw new Exception("Identified a stale target after reload");

        // Odin's route needs the first wish for Invisibility.
        var use = Aim();
        touch.Commit(use);
        if (app.Perform(use)) throw new Exception("Repeated Identification");
        app.Restore(app.Checkpoint());
        wand = hero.FindItem(target);
        if (app.Turn != 1 || hero.FindItem(source) != null || !wand.Identified || wand.Bonus != 2 ||
            hero.Memory.Find(target) == null || hero.FindItem(other).Identified)
            throw new Exception("Expected only the selected wand identified on reload");
        var wish = app.Open(touch.Option(target, Command.EnterWish), false).Choices.Single();
        if (!app.Perform(wish, "ring of invisibility") || app.Turn != 2 || wand.Bonus != 1 ||
            hero.FindItem("Ring_Invisibility")?.Owner != hero)
            throw new Exception("Could not wish with the newly identified wand");

        foreach (var state in new[] { ItemState.is_Blessed, ItemState.is_Cursed, ItemState.is_Normal }) {
            app.Restore(start);
            scroll = hero.FindItem(source);
            scroll.State = state;
            scroll.Identified = false;
            bool bless = state == ItemState.is_Blessed;
            hero.FindItem(target).Identified = hero.FindItem(other).Identified = !bless;
            if (state == ItemState.is_Normal)
                hero.AddEffect(EffectID.eid_Confusion, state, EffectAction.ea_Persistent, 5, "");
            touch.Commit(Aim());
            if (app.Turn != 1 || hero.FindItem(source) != null || hero.FindItem(target).Identified != bless ||
                hero.FindItem(other).Identified != bless)
                throw new Exception("Unexpected Identification inventory result for " + state);
        }
        Console.WriteLine("OK  Identification, canceled and stale targets, wish after reload, blessing, curse and confusion");
    }
}
