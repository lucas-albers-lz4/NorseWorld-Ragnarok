using BSLib;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Mobile;
using NWR.Universe;
using NWR.Tests.Integration.Scenarios;

// Replay the same generated world, merchant rolls and travel as EyeAcquisitionTests.
internal static class EyeChecks
{
    const string Eye = "Amulet_SertrudEye";
    const string Sale = "Scroll_Enchantment";

    public static void Run(string root, byte[] start, string mode)
    {
        bool mixed = mode == "--eyes-mixed";
        bool transport = mode is "--eyes-transport" or "--hammer";
        const string passage = "Scroll_Transport";
        using var seed = new SeededEngine(71);
        using var app = new Midgard(root, start);
        var touch = new TouchRoute(app);
        var game = GlobalVars.nwrGame;
        var hero = game.Player;

        int Count(string sign) => Enumerable.Range(0, hero.Items.Count).Select(i => hero.Items[i])
            .Where(i => i.Entry.Sign == sign).Sum(i => i.Count);

        void Take(string sign)
        {
            var floor = hero.CurrentField.Items;
            var item = Enumerable.Range(0, floor.Count).Select(i => floor[i])
                .First(i => i.Entry.Sign == sign && i.State == ItemState.is_Normal);
            touch.Walk(item.Location);
            touch.Commit(touch.Ground().Choices.Single(c => c.Command == Command.PickUp && c.Id == item.UID));
            if (item.Owner != hero) throw new Exception("Failed to collect " + sign);
        }

        void SellScrolls()
        {
            int coins = hero.Money, turn = app.Turn;
            for (int i = 0; i < 2; i++) {
                var sell = touch.Option(Sale, Command.Sell);
                if (sell.Label != "Sell for 3750 gold" || !app.Perform(sell)) throw new Exception("Scroll sale failed");
            }
            if (Count(Sale) != 0 || hero.Money != coins + 7500 || app.Turn != turn)
                throw new Exception("Expected 7500 gold from two Enchantment scrolls");
        }

        void Reload(int land, int eyes, int gold)
        {
            int turn = app.Turn;
            string position = app.Position;
            app.Restore(app.Checkpoint());
            hero = game.Player;
            touch.At(land, turn, position);
            if (Count(Eye) != eyes || hero.Money != gold || !hero.FindItem("Ring_SoulTrapping").InUse ||
                touch.Ground().Choices.Any(c => c.Command == Command.Pay))
                throw new Exception("Eyes, purse, ring or payment changed after reload");
        }

        if (app.Turn != 0 || hero.Entry.Sign != "Viking" || Count(Eye) != 0 || Count(Sale) != 0)
            throw new Exception("Expected a fresh Viking");
        touch.ReachFortress();
        if (hero.LayerID != GlobalVars.Layer_GodsFortress || hero.Money != 682)
            throw new Exception("Missed the fortress");
        using var route = new SeededEngine(69);
        Take(Sale);
        Take(Sale);
        if (transport) Take(passage);
        Take("Scroll_Traveling");
        Take("Potion_Curing");
        Take("Scroll_Recall");
        using (mixed ? new SeededEngine(493) : null)
            touch.Commit(touch.Option("Scroll_Recall", Command.Read));
        if (hero.CurrentField.LandID != GlobalVars.Land_Village) throw new Exception("Recall failed");
        if (mixed) {
            SellScrolls();
            // Direct engine trading leaves the shop exit closed until the trader
            // moves. Touch opens it immediately on payment. Carry the first debt
            // through the reload and the same six waiting turns before paying.
            void CheckCredit(int turn, int debt)
            {
                var shop = hero.CurrentField.FindBuilding(hero.PosX, hero.PosY);
                if (!app.Ready || app.Turn != turn || Count(Eye) != 1 || hero.Money != 6982 + debt ||
                    shop?.Holder is not NWCreature seller || hero.GetDebt(seller.Name) != debt || shop.Doors.Count == 0)
                    throw new Exception("Incorrect village Eye balance");
                foreach (var door in shop.Doors)
                    if (door.State != (debt == 0 ? DoorState.Opened : DoorState.Closed))
                        throw new Exception("Village shop doors disagree with the Eye balance");
            }
            int bought = app.Turn;
            var first = touch.Ground().Choices.Single(c => c.Command == Command.Buy &&
                game.FindEntity(c.Id) is Item item && item.Entry.Sign == Eye);
            if (!app.Perform(first)) throw new Exception("Eye purchase on credit failed");
            CheckCredit(bought, 1200);
            app.Restore(app.Checkpoint());
            hero = game.Player;
            CheckCredit(bought, 1200);
            foreach (var (refresh, count) in new[] { (15, 2), (91, 3) }) {
                if (hero.CurrentField.Items.FindByCLSID(game.FindDataEntry(Eye).GUID) != null)
                    throw new Exception("Expected village stock to run out");
                using (new SeededEngine(refresh)) {
                    if (count == 2) {
                        touch.Move(4, 6);
                        CheckCredit(bought + 6, 1200);
                        var pay = touch.Ground().Choices.Single(c => c.Command == Command.Pay);
                        if (pay.Label != "Pay 1200 gold" || !app.Perform(pay)) throw new Exception("Payment failed");
                        CheckCredit(bought + 6, 0);
                    }
                    touch.BuySupply(Eye, 1200, 575);
                }
                Reload(GlobalVars.Land_Village, count, 8182 - 1200 * count);
            }
        }
        using (new SeededEngine(mixed ? 58 : 2)) touch.BuySupply("Potion_Mead", 60, 850);
        touch.Commit(touch.Option("Potion_Mead", Command.Use));
        if (!hero.Confused) throw new Exception("Expected confusion");
        using (new SeededEngine(126)) touch.Commit(touch.Option("Scroll_Traveling", Command.Read));
        if (hero.CurrentField.LandID != GlobalVars.Land_Bazaar) throw new Exception("Missed the Bazaar");
        touch.Commit(touch.Option("Potion_Curing", Command.Use));
        touch.Walk(new ExtPoint(11, 3), 100);
        if (!mixed) SellScrolls();
        var offers = touch.Ground().Choices.Where(c => c.Command == Command.Buy &&
            game.FindEntity(c.Id) is Item item && item.Entry.Sign == Eye).ToArray();
        if (offers.Length != (mixed ? 2 : 5)) throw new Exception("Unexpected Bazaar Eye stock");
        foreach (var offer in offers) touch.Buy(Eye, 1200, offer.Id);
        Reload(GlobalVars.Land_Bazaar, 5, 2122);
        if (hero.CurrentField.Items.FindByCLSID(game.FindDataEntry(Eye).GUID) != null)
            throw new Exception("Sold Eyes returned to stock");
        if (transport) {
            var seller = ((NWCreature)hero.CurrentField.FindBuilding(hero.PosX, hero.PosY).Holder).Name;
            if (hero.GetDebt(seller) != 0 || Count(passage) != 1)
                throw new Exception("Expected a paid Bazaar purchase and one return scroll");
            using (mode == "--hammer" ? new SeededEngine(43) : null)
                touch.Commit(touch.Option(passage, Command.Read));
            if (hero.CurrentField.LandID != GlobalVars.Land_Village) throw new Exception("Missed the village");
            Reload(GlobalVars.Land_Village, 5, 2122);
            if (hero.GetDebt(seller) != 0 || Count(passage) != 0)
                throw new Exception("Bazaar debt or spent Transport returned on reload");
            Console.WriteLine($"OK  Transport returned the Viking to the village at {app.Position}");
        }
        if (mode == "--hammer") {
            new ThokkChecks(app).DeliverPurchasedHammer(Take);
            return;
        }
        string result = $"{Count(Eye)} {app.Turn} {hero.Money}";
        string key = mode switch {
            "--eyes-mixed" => "MIDGARD_EYES_MIXED_RESULT",
            "--eyes-transport" => "MIDGARD_EYES_TRANSPORT_RESULT",
            _ => "MIDGARD_EYES_RESULT"
        };
        if (Environment.GetEnvironmentVariable(key) is string path && File.ReadAllText(path) != result)
            throw new Exception($"Engine returned {File.ReadAllText(path)}, touch returned {result}");
        Console.WriteLine($"OK  Five Eyes with {hero.Money} gold after reload on turn {app.Turn}");
    }
}
