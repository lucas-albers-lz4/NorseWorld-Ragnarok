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

    record Loot(string Sign, int Count, int Land = -1,
        (int Layer, int FieldX, int FieldY, int X, int Y)? Site = null)
    {
        public bool Lost => Sign is "Amulet_Ethereality" or "Amulet_Might" or "BlazingCape" or
            "CrystalGloves" or "KnowledgeHelm" or "NorseBoots" or "WarVest";
    }

    static void CheckArtifacts(IEnumerable<Loot> loot)
    {
        var artifacts = loot.Where(i => i.Lost).ToArray();
        var lands = new HashSet<int> { GlobalVars.Land_Crypt, GlobalVars.Land_Wasteland,
            GlobalVars.Land_SlaeterSea, GlobalVars.Land_Muspelheim };
        if (artifacts.Any(i => i.Count != 1 || !lands.Remove(i.Land)) || lands.Count != 0 ||
            artifacts.Select(i => i.Sign).Distinct().Count() != 4)
            throw new Exception("Expected one distinct lost artifact in each of four lands");
    }

    static IEnumerable<Loot> Quantities(NWGameSpace game)
    {
        var hero = game.Player;
        for (int n = 0; n < hero.Items.Count; n++)
            yield return new Loot(hero.Items[n].Entry.Sign, hero.Items[n].Count);
        for (int i = 0; i < game.LayersCount; i++) {
            var layer = game.GetLayer(i);
            for (int y = 0; y < layer.H; y++)
            for (int x = 0; x < layer.W; x++) {
                var field = layer.GetField(x, y);
                for (int n = 0; n < field.Items.Count; n++) {
                    var item = field.Items[n];
                    yield return new Loot(item.Entry.Sign, item.Count, field.LandID, (i, x, y, item.PosX, item.PosY));
                }
            }
        }
    }

    public static void Run(string root)
    {
        using var app = new Midgard(root);
        var game = GlobalVars.nwrGame;
        var fresh = Quantities(game).ToArray();
        CheckArtifacts(fresh);
        app.Restore(app.Checkpoint());
        if (!fresh.SequenceEqual(Quantities(game))) throw new Exception("Quick start quantities changed on restore");

        // Read the unmodified bundled fixture, then simulate an older checkpoint.
        game.LoadGame(8);
        var original = Quantities(game).ToArray();
        if (original.Any(i => i.Lost) || original.Length + 4 != fresh.Length || original.Count(i => i.Count == 0) != 777)
            throw new Exception("Unexpected Viking fixture contents");
        // Adding an artifact can reorder the loose items in that field.
        static IEnumerable<Loot> BySite(IEnumerable<Loot> loot) =>
            loot.OrderBy(i => i.Site).ThenBy(i => i.Sign).ThenBy(i => i.Count);
        foreach (var (before, after) in BySite(original).Zip(BySite(fresh.Where(i => !i.Lost)))) {
            bool validCount = (before.Sign, before.Count) switch {
                (_, > 0) => after.Count == before.Count,
                ("Arrow" or "Bolt", _) => after.Count is >= 2 and <= 25,
                _ => after.Count == 1
            };
            if (before with { Count = after.Count } != after || !validCount)
                throw new Exception($"Unexpected Viking quantity change {before} to {after}");
        }
        app.Restore(app.Checkpoint());
        if (!original.SequenceEqual(Quantities(game))) throw new Exception("Legacy checkpoint was rewritten");

        app.Restore(null);
        CheckArtifacts(Quantities(game));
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
        Console.WriteLine("OK  Viking loot, four lost artifacts, ammo, legacy restore, pickup, sale and Enchantment");
    }
}
