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
    const string Eye = "Amulet_SertrudEye";

    void DeliverHammer()
    {
        using var route = new SeededEngine(58);
        using (new SeededEngine(43)) Play(GlobalVars.Land_GodsFortress);
        Walk(37, 5);
        Walk(47, 5);
        // Unlike the engine replay, the Viking comes home from Tyr healthy.
        // Keep one cure for the infection in Grynr Halls.
        if (hero.Effects.FindEffectByID(EffectID.eid_Fever) != null) throw new Exception("Unexpected early Fever");
        TakeOne("Potion_Curing", 46, 14);
        Walk(47, 5);
        Walk(37, 5);
        var sale = TakeOne("Scroll_Enchantment", 33, 14);
        var travel = TakeOne("Scroll_Traveling", 37, 14);
        TakeOne("Scroll_Blessing", 40, 14);
        TakeOne("Scroll_Transport", 38, 14);
        var wand = hero.FindItem("Wand_Wishing");
        foreach (var (x, y) in new[] { (38, 15), (36, 16), (37, 16), (39, 16) }) {
            int before = wand.Bonus;
            TakeOne("Scroll_Recharging", x, y);
            ApplyScroll("Scroll_Recharging", wand);
            if (wand.Bonus != before + 1) throw new Exception("Recharging failed");
        }
        touch.Commit(touch.Option("Scroll_Transport", Command.Read));
        if (hero.CurrentField.EntryID != GlobalVars.Field_Bazaar) throw new Exception("Missed Bazaar");
        Walk(11, 3);
        BuyEyes(sale);
        for (int count = 4; count <= 5; count++) {
            Wish(wand, "amulet of Sertrud Eye");
            if (Eyes() != count) throw new Exception("Missing wished Eye");
        }
        for (int i = 0; i < 2; i++) {
            int before = hero.Effects.FindEffectByID(EffectID.eid_Invulnerable)?.Duration ?? 0;
            Wish(wand, "potion of invulnerability");
            Drink("Invulnerability");
            if ((hero.Effects.FindEffectByID(EffectID.eid_Invulnerable)?.Duration ?? 0) <= before)
                throw new Exception("Protection did not increase");
        }
        ApplyScroll("Scroll_Blessing", travel);
        // Pin the Crossroads landing separately from the Bazaar rolls.
        using (new SeededEngine(43)) touch.Commit(touch.Option("Scroll_Traveling", Command.Read));
        CrossToHalls();
        var hammer = SolvePits();
        using (new SeededEngine(47)) Play(GlobalVars.Land_Valhalla);
        var thor = game.FindCreature(GlobalVars.cid_Thor);
        Approach(thor, hammer);
        if (hammer.Owner == hero) touch.Move(4);
        if (hammer.Owner != thor || !hammer.InUse) throw new Exception("Thor did not equip Mjollnir");
        Console.WriteLine($"Thor accepted Mjollnir on turn {app.Turn}");
        if (hero.Effects.FindEffectByID(EffectID.eid_Fever) == null) throw new Exception("Expected Fever");
        Drink("Curing");
        ReturnHome(deliveries: 4);
        DeliverSpear();
    }

    Item TakeOne(string sign, int x, int y)
    {
        var items = hero.CurrentField.Items;
        var supply = Enumerable.Range(0, items.Count).Select(i => items[i])
            .First(item => item.Entry.Sign == sign && item.PosX == x && item.PosY == y);
        return Take(sign, x, y, supply);
    }

    int Eyes() => Enumerable.Range(0, hero.Items.Count).Select(i => hero.Items[i])
        .Where(item => item.Entry.Sign == Eye).Sum(item => item.Count);

    void BuyEyes(Item sale)
    {
        int turn = app.Turn;
        var merchant = (NWCreature)hero.CurrentField.FindBuilding(11, 3).Holder;
        var offers = touch.Ground().Choices.Where(c => c.Command == Command.Buy &&
            game.FindEntity(c.Id) is Item item && item.Entry.Sign == Eye).ToArray();
        if (offers.Length != 3 || hero.Money != 940 || !app.Perform(touch.Option("Scroll_Enchantment", Command.Sell)) ||
            sale.Owner != hero.CurrentField || hero.Money != 4690) throw new Exception("Bazaar sale failed: " + offers.Length);
        for (int i = 0; i < offers.Length; i++) {
            var offer = touch.Ground().Choices.Single(c => c.Command == Command.Buy && c.Id == offers[i].Id);
            if (!app.Perform(offer) || Eyes() != i + 1 || hero.GetDebt(merchant.Name) != 1200 * (i + 1))
                throw new Exception("Eye purchase failed");
        }
        if (!app.Perform(touch.Ground().Choices.Single(c => c.Command == Command.Pay)) ||
            hero.GetDebt(merchant.Name) != 0 || hero.Money != 1090 || app.Turn != turn)
            throw new Exception("Failed to settle Bazaar debt");
        Console.WriteLine($"Bought three Eyes on turn {app.Turn}");
    }

    void CrossToHalls()
    {
        if (hero.CurrentField.LandID != GlobalVars.Land_Crossroads) throw new Exception("Missed Crossroads");
        int start = app.Turn;
        while (hero.CurrentField.LandID == GlobalVars.Land_Crossroads) {
            int dir = FieldPlay.StepAcrossDisks(hero, FieldPlay.Order, tile => tile == PlaceID.pid_cr_w || tile == PlaceID.pid_cr_wl);
            if (dir == Directions.DtNone || app.Turn - start >= 100) throw new Exception("No route across disks");
            Step(dir);
        }
        if (hero.LayerID != GlobalVars.Layer_GrynrHalls) throw new Exception("Missed Grynr Halls");
    }

    List<(int, int)> OpenPits()
    {
        var pits = new List<(int, int)>();
        var field = hero.CurrentField;
        for (int y = 0; y < field.Height; y++)
            for (int x = 0; x < field.Width; x++)
                if (field.GetTile(x, y).ForeBase == PlaceID.pid_SmallPit) pits.Add((x, y));
        return pits;
    }

    Item SolvePits(Func<int>? nextStep = null)
    {
        int start = app.Turn;
        if (OpenPits().Count != 5) throw new Exception("Expected five open pits");
        for (int remaining = 5; remaining > 0; remaining--) {
            int dir;
            while ((dir = nextStep?.Invoke() ?? FieldPlay.StepToPit(hero)) != Directions.DtPlace) {
                if (app.Turn - start >= 220) throw new Exception("No route to pit");
                Step(dir);
            }
            var field = hero.CurrentField;
            var pit = field.GetTile(hero.PosX, hero.PosY);
            if (Eyes() != remaining || field.Items.FindByCLSID(GlobalVars.iid_Mjollnir) != null)
                throw new Exception("Unexpected pit state");
            touch.Commit(touch.Option(Eye, Command.Drop));
            if (Eyes() != remaining - 1 || pit.ForeBase == PlaceID.pid_SmallPit ||
                field.Items.FindByCLSID(GlobalVars.iid_Amulet_SertrudEye) != null)
                throw new Exception("Eye did not fill one pit");
            if (remaining == 4) {
                int turn = app.Turn;
                var pits = OpenPits();
                app.Restore(app.Checkpoint());
                if (turn != app.Turn || pits.Count != 3 || !pits.SequenceEqual(OpenPits()) || Eyes() != 3 ||
                    hero.Effects.FindEffectByID(EffectID.eid_Invisibility)?.Source != hero.FindItem("Ring_Invisibility"))
                    throw new Exception("Mid-puzzle reload changed the remaining pits, Eyes or protection");
            }
        }
        if (OpenPits().Count != 0) throw new Exception("Unfilled pits");
        var hammer = Take("Mjollnir", hero.PosX, hero.PosY);
        if (game.CheckQuestItem(GlobalVars.iid_Mjollnir, GlobalVars.cid_Thor) != QuestItemState.Founded)
            throw new Exception("Missing recovered hammer");
        Console.WriteLine($"Recovered Mjollnir on turn {app.Turn}");
        return hammer;
    }

    void CheckHammer()
    {
        var thor = game.FindCreature(GlobalVars.cid_Thor);
        int id = GlobalVars.iid_Mjollnir;
        var hammer = Enumerable.Range(0, thor.Items.Count).Select(i => thor.Items[i]).Single(i => i.CLSID == id);
        var quest = Enumerable.Range(0, game.QuestsCount).Select(game.GetQuest).OfType<MainQuest>()
            .Single(q => q.ArtefactID == id);
        if (hammer.Owner != thor || hammer.Count != 1 || !quest.IsComplete || quest.Stage != QuestItemState.Completed ||
            game.CheckQuestItem(id, GlobalVars.cid_Thor) != QuestItemState.Completed ||
            hero.Effects.FindEffectByID(EffectID.eid_Fever) != null) throw new Exception("Thor exchange failed");
        foreach (var sign in new[] { "Mjollnir", Eye, "Scroll_Transport", "Scroll_Traveling", "Potion_Curing", "Potion_Invulnerability" })
            if (hero.FindItem(sign) != null) throw new Exception("Unexpected remaining " + sign);
    }
}
