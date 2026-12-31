using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Harness;
using NWR.Items;
using NWR.Mobile;
using NWR.Tests.Integration;
using ZRLib.Core;
using ZRLib.Map;

internal static class ScrollChecks
{
    public static async Task Run(string root)
    {
        using var app = new Midgard(root);
        var game = GlobalVars.nwrGame;
        var hero = game.Player;
        Item Supply(string sign, bool known = true)
        {
            var scroll = TestWorld.SpawnItem(hero, "Scroll_" + sign, 1, known);
            scroll.State = ItemState.is_Normal;
            return scroll;
        }
        Panel Inspect(Item item)
        {
            var inventory = app.Open(new("", Command.Inventory), false);
            var entry = inventory.Choices.Single(c => c.Id == item.UID);
            var panel = app.Open(entry, false);
            if (entry.Label != item.GetName(hero.Blindness) || panel.Title != entry.Label)
                throw new Exception("Unmasked scroll name");
            return panel;
        }
        Choice Read(Item item) => Inspect(item).Choices.Single(c => c.Label == "Read");
        void Consume(string sign)
        {
            var scroll = hero.FindItem("Scroll_" + sign);
            int turn = app.Turn;
            var read = Read(scroll);
            bool masked = !scroll.Identified || hero.Blindness;
            var name = scroll.Entry.Name;
            var messages = ((HeadlessHost)GlobalVars.nwrHost).Messages;
            int before = messages.Count;
            if (read.OpensPanel || !app.Perform(read) || !app.Ready || app.ChoosingLanding ||
                app.Turn != turn + 1 || hero.Items.IndexOf(scroll) >= 0 || app.Perform(read))
                throw new Exception($"Failed to read {sign} exactly once");
            if (masked && messages.Skip(before).Any(m => m.Contains(name, StringComparison.OrdinalIgnoreCase)))
                throw new Exception("Read message exposed a masked scroll");
        }

        hero.SetRecallPos();
        Supply("Recall");
        var map = Supply("Cartography");
        Supply("TimeStop");
        var knowledge = Supply("Knowledge", false);
        var target = Supply("Enchantment", false);
        var start = app.Checkpoint();
        if (Environment.GetEnvironmentVariable("MIDGARD_SCROLL_FIXTURE") is string path)
            File.WriteAllBytes(path, start);

        var unsupported = Read(target);
        var notice = app.Open(unsupported, false);
        if (knowledge.Identified || target.Identified || !unsupported.OpensPanel ||
            notice.Title != "Cannot read" || notice.Text.Contains(target.Entry.Name) ||
            app.Perform(unsupported) || app.Perform(new("Read", Command.Read, target.UID)) ||
            app.Perform(Read(knowledge) with { Id = target.UID }) || app.Turn != 0)
            throw new Exception("Unsupported scroll leaked identity or committed a turn");
        target.Identified = true;
        if (Inspect(target).Choices.Any(c => c.Label == "Read"))
            throw new Exception("Targeted scroll available without a target");
        hero.AddEffect(EffectID.eid_Blindness, ItemState.is_Normal, EffectAction.ea_Persistent, 5, "");
        if (!Read(target).OpensPanel || Read(map).OpensPanel) throw new Exception("Blind reading");
        Consume("Cartography");
        if (!hero.CurrentField.GetTile(0, 0).HasState(BaseTile.TS_VISITED)) throw new Exception("Map not revealed");

        app.Restore(start);
        var stale = Read(hero.FindItem("Scroll_Recall"));
        app.Act(3);
        if (app.Position != "32, 11" || app.Perform(stale)) throw new Exception("Stale read");
        Consume("Recall");
        app.Restore(app.Checkpoint());
        if (app.Position != "33, 11" || app.Turn != 2 || hero.FindItem("Scroll_Recall") != null)
            throw new Exception("Recall lost on reload");
        Consume("Knowledge");
        Consume("TimeStop");
        if (!game.TimeStop) throw new Exception("Time did not stop");

        app.Restore(start);
        hero.AddEffect(EffectID.eid_Confusion, ItemState.is_Normal, EffectAction.ea_Persistent, 5, "");
        var other = Read(hero.FindItem("Scroll_Recall"));
        hero.FindItem("Scroll_TimeStop").Identified = false;
        if (!app.Perform(Read(hero.FindItem("Scroll_TimeStop"))) || !app.ForcedTurnPending || app.Perform(other) ||
            hero.FindItem("Scroll_TimeStop") != null || hero.Effects.FindEffectByID(EffectID.eid_HurtleThroughTime) == null ||
            !((HeadlessHost)GlobalVars.nwrHost).Messages.Contains(BaseLocale.GetStr(RS.rs_GarbleWords)) ||
            ((HeadlessHost)GlobalVars.nwrHost).Messages.Any(m => m.Contains("scroll of time stop", StringComparison.OrdinalIgnoreCase)))
            throw new Exception("Confused Time Stop did not begin forced travel");
        var flight = hero.Effects.FindEffectByID(EffectID.eid_HurtleThroughTime);
        flight.Duration = 120;
        int frames = 0;
        if (await app.ResolveForcedTurnsAsync(() => frames++, () => frames == 4) ||
            flight.Duration != 117 || !app.ForcedTurnPending)
            throw new Exception("Cancelled time travel advanced after disposal");
        int startTurn = app.Turn;
        if (!await app.ResolveForcedTurnsAsync(() => frames++, () => frames > 130) ||
            app.ForcedTurnPending || app.Dead || app.Turn - startTurn < 117 ||
            hero.Effects.FindEffectByID(EffectID.eid_HurtleThroughTime) != null)
            throw new Exception($"Time travel failed to end after {app.Turn - startTurn} turns");
        Console.WriteLine($"Time travel processed {app.Turn - startTurn} remaining turns in {frames - 4} frames");
        Console.WriteLine("OK  Scroll reading, masked names, cancellation, Recall reload and confused Time Stop");

        app.Restore(start);
        Supply("Transport");
        Consume("Transport");
        app.Restore(app.Checkpoint());
        if (app.Turn != 1 || game.Player.CurrentField.EntryID != GlobalVars.Field_Bazaar ||
            game.Player.FindItem("Scroll_Transport") != null)
            throw new Exception("Transport to the Bazaar lost on reload");
        Supply("Transport");
        Consume("Transport");
        app.Restore(app.Checkpoint());
        if (app.Turn != 2 || game.Player.CurrentField.LandID != GlobalVars.Land_Village ||
            game.Player.FindItem("Scroll_Transport") != null)
            throw new Exception("Transport to the village lost on reload");
        Console.WriteLine("OK  Transport to the Bazaar and back to the village across reloads");
    }
}
