using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Mobile;
using NWR.Tests.Integration;

internal static class QuickStartChecks
{
    const string Scroll = "Scroll_Enchantment";

    static IEnumerable<(string Sign, int Count)> Quantities(NWGameSpace game)
    {
        var hero = game.Player;
        for (int n = 0; n < hero.Items.Count; n++)
            yield return (hero.Items[n].Entry.Sign, hero.Items[n].Count);
        for (int i = 0; i < game.LayersCount; i++) {
            var layer = game.GetLayer(i);
            for (int y = 0; y < layer.H; y++)
            for (int x = 0; x < layer.W; x++) {
                var field = layer.GetField(x, y);
                for (int n = 0; n < field.Items.Count; n++) {
                    var item = field.Items[n];
                    yield return (item.Entry.Sign, item.Count);
                }
            }
        }
    }

    public static void Run(string root)
    {
        using var app = new Midgard(root);
        var game = GlobalVars.nwrGame;
        var fresh = Quantities(game).ToArray();
        app.Restore(app.Checkpoint());
        if (!fresh.SequenceEqual(Quantities(game))) throw new Exception("Quick start quantities changed on restore");

        // Read the unmodified bundled fixture, then simulate an older checkpoint.
        game.LoadGame(8);
        var original = Quantities(game).ToArray();
        if (original.Length != fresh.Length || original.Count(i => i.Count == 0) != 777)
            throw new Exception("Unexpected Viking fixture contents");
        foreach (var (before, after) in original.Zip(fresh)) {
            bool validCount = before switch {
                (_, > 0) => after.Count == before.Count,
                ("Arrow" or "Bolt", _) => after.Count is >= 2 and <= 25,
                _ => after.Count == 1
            };
            if (before.Sign != after.Sign || !validCount)
                throw new Exception($"Unexpected Viking quantity change {before} to {after}");
        }
        app.Restore(app.Checkpoint());
        if (!original.SequenceEqual(Quantities(game))) throw new Exception("Legacy checkpoint was rewritten");

        app.Restore(null);
        var hero = game.Player;
        var field = game.GetField(GlobalVars.Layer_Svartalfheim3, 1, 0);
        var scroll = (Item)field.Items.FindByCLSID(game.FindDataEntry(Scroll).GUID);
        if (scroll.PosX != 61 || scroll.PosY != 8 || scroll.Count != 1 || scroll.Weight != 1 || scroll.Price != 7500)
            throw new Exception("Great Caves Enchantment drop");
        TestWorld.ClearCreatures(field);
        hero.TransferTo(field.Layer.EntryID, 1, 0, 61, 8, StaticData.MapArea, true, false);
        float weight = hero.TotalWeight;
        var pickup = app.Open(new("", Command.Ground), false).Choices.Single(c => c.Id == scroll.UID);
        if (!app.Perform(pickup) || scroll.Owner != hero || Math.Abs(hero.TotalWeight - weight - 1) > 0.001)
            throw new Exception("Enchantment pickup weight");

        // Branch at pickup to sell and read the same drop.
        var collected = app.Checkpoint();
        var village = game.GetField(GlobalVars.Layer_Midgard, 2, 2);
        hero.TransferTo(GlobalVars.Layer_Midgard, 2, 2, 46, 8, StaticData.MapArea, true, false);
        var trader = (NWCreature)village.FindBuilding(46, 8).Holder;
        int coins = hero.Money, till = trader.Money;
        if (!trader.CanBuy(scroll, hero)) throw new Exception("Enchantment sale unavailable");
        trader.Buy(scroll, hero, true);
        if (scroll.Owner != village || hero.Money != coins + 3750 || trader.Money != till - 3750)
            throw new Exception("Enchantment sale");

        app.Restore(collected);
        var anvil = TestWorld.SpawnItem(hero, "Anvil", 1, true);
        var target = new EffectExt();
        target.SetParam(EffectParams.ep_Item, anvil);
        hero.UseItem(hero.FindItem(Scroll), target);
        if (hero.FindItem(Scroll) != null || hero.FindItem("PlatinumAnvil") != anvil)
            throw new Exception("Restored Enchantment failed to upgrade anvil");
        Console.WriteLine("OK  Viking loot, ammo, legacy restore, pickup, sale and Enchantment");
    }
}
