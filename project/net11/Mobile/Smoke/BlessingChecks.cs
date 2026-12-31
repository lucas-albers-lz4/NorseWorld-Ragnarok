using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Harness;
using NWR.Items;
using NWR.Mobile;
using NWR.Tests.Integration;
using ZRLib.Core;

internal static class BlessingChecks
{
    public static void Run(string root)
    {
        using var app = new Midgard(root);
        var game = GlobalVars.nwrGame;
        var hero = game.Player;
        var host = (HeadlessHost)GlobalVars.nwrHost;
        const string blessing = "Scroll_Blessing", traveling = "Scroll_Traveling";
        var scroll = TestWorld.SpawnItem(hero, blessing, 1, true);
        var travel = TestWorld.SpawnItem(hero, traveling, 1, true);
        scroll.State = travel.State = ItemState.is_Normal;
        var start = app.Checkpoint();
        if (Environment.GetEnvironmentVariable("MIDGARD_BLESSING_FIXTURE") is string path)
            File.WriteAllBytes(path, start);

        // The desktop action asks for an item, but by the time the inventory
        // can answer, the source scroll itself is no longer a carried target.
        bool asked = false;
        var original = host.TargetRequested;
        host.TargetRequested = (effect, source, mode, ext) =>
            asked = effect == EffectID.eid_Blessing && source == scroll && ext.IsRequire(EffectParams.ep_Item);
        try { game.DoPlayerAction(CreatureAction.caItemUse, scroll.UID); }
        finally { host.TargetRequested = original; }
        if (!asked || hero.Items.IndexOf(scroll) >= 0) throw new Exception("Unexpected Blessing prompt");

        void Reset()
        {
            app.Restore(start);
            scroll = hero.FindItem(blessing);
            travel = hero.FindItem(traveling);
        }
        Choice Read(Item item)
        {
            var entry = app.Open(new("", Command.Inventory), false).Choices.Single(c => c.Id == item.UID);
            return app.Open(entry, false).Choices.Single(c => c.Label == "Read");
        }
        Choice Aim()
        {
            var read = Read(scroll);
            var panel = app.Open(read, false);
            var equipped = hero.FindItem("Mace");
            if (!read.OpensPanel || panel.Title != scroll.GetName(hero.Blindness) ||
                panel.Choices.Any(c => c.Target == scroll.UID) ||
                !panel.Choices.Any(c => c.Target == equipped.UID) ||
                app.Turn != 0 || hero.Items.IndexOf(scroll) < 0) throw new Exception("Blessing selection");
            var choice = panel.Choices.Single(c => c.Target == travel.UID);
            if (choice.Label != travel.GetName(hero.Blindness)) throw new Exception("Revealed scroll target");
            return choice;
        }
        void Commit(ItemState expected)
        {
            var choice = Aim();
            if (!app.Perform(choice) || app.Perform(choice) || app.Turn != 1 ||
                hero.FindItem(blessing) != null || hero.FindItem(traveling) != travel || travel.State != expected)
                throw new Exception("Blessing failed to consume one scroll and one turn");
        }

        Reset();
        scroll.Identified = travel.Identified = false;
        var cancelled = Aim();
        app.Open(new("", Command.Inventory), false);
        if (app.Perform(cancelled) || app.Turn != 0 || scroll.Identified || travel.Identified ||
            hero.FindItem(blessing) != scroll || travel.State != ItemState.is_Normal)
            throw new Exception("Closing the target list read a scroll");

        Reset();
        var stale = Aim();
        if (app.Perform(stale with { Target = scroll.UID }) || app.Perform(stale with { Id = travel.UID }))
            throw new Exception("Forged Blessing target");
        travel.State = ItemState.is_Cursed;
        if (app.Perform(stale)) throw new Exception("Accepted a changed target");
        travel.State = ItemState.is_Normal;
        hero.DropItem(travel);
        if (app.Perform(stale) || app.Turn != 0 || hero.FindItem(blessing) != scroll)
            throw new Exception("Blessed a dropped scroll");
        Reset();
        stale = Aim();
        hero.DropItem(scroll);
        if (app.Perform(stale) || app.Turn != 0) throw new Exception("Read a dropped scroll");
        Reset();
        stale = Aim();
        app.Act(4);
        if (app.Perform(stale) || app.Turn != 1) throw new Exception("Old turn accepted");
        Reset();
        stale = Aim();
        Reset();
        if (app.Perform(stale)) throw new Exception("Old pack accepted");

        var other = TestWorld.SpawnItem(hero, blessing, 1, true);
        other.State = ItemState.is_Normal;
        var second = app.Open(Read(scroll), false).Choices.Single(c => c.Target == other.UID);
        if (!app.Perform(second) || app.Turn != 1 || hero.FindItem(blessing) != other ||
            other.State != ItemState.is_Blessed) throw new Exception("Second copy could not be blessed");
        Reset();
        scroll.State = ItemState.is_Cursed;
        Commit(ItemState.is_Normal);
        Reset();
        travel.State = ItemState.is_Cursed;
        Commit(ItemState.is_Normal);
        Reset();
        hero.AddEffect(EffectID.eid_Confusion, ItemState.is_Normal, EffectAction.ea_Persistent, 5, "");
        if (!app.Perform(Aim()) || app.Turn != 1 || hero.FindItem(blessing) != null ||
            !host.Messages.Contains(BaseLocale.GetStr(RS.rs_YouveBlessedAllItemsInInventory)))
            throw new Exception("Confused Blessing bypassed the engine's inventory roll");

        Reset();
        Commit(ItemState.is_Blessed);
        app.Restore(app.Checkpoint());
        travel = hero.FindItem(traveling);
        if (app.Turn != 1 || travel.State != ItemState.is_Blessed || hero.FindItem(blessing) != null ||
            !app.Perform(Read(travel)) || app.Turn != 2 || hero.FindItem(traveling) != null ||
            hero.CurrentField.LandID != GlobalVars.Land_Crossroads)
            throw new Exception("Saved Blessing did not carry Traveling to the Crossroads");
        Console.WriteLine("OK  Blessing targets, cancellation, stale choices, curses, confusion and Traveling after reload");
    }
}
