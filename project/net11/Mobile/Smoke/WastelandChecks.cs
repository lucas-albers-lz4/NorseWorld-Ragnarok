using NWR.Game;
using NWR.Game.Types;
using NWR.Mobile;
using NWR.Tests.Integration.Scenarios;

// Replay the Blacksmith's pre-purchase checkpoint exported by
// WastelandAccessTests with MIDGARD_WASTELAND_START. Only touch actions
// advance this route. The village stock rolls and red exit are seeded.
internal static class WastelandChecks
{
    public static void Run(string root, byte[] start)
    {
        using var seed = new SeededEngine(71);
        using var app = new Midgard(root, start);
        var game = GlobalVars.nwrGame;
        var hero = game.Player;
        const int nw = 0, north = 1, ne = 2, west = 3, wait = 4, east = 5, sw = 6, se = 8;

        void At(int land, int turn, string position)
        {
            if (!app.Ready || app.Turn != turn || app.Position != position || hero.CurrentField.LandID != land)
                throw new Exception($"Unexpected location {app.Position} in land {hero.CurrentField.LandID} on turn {app.Turn}");
        }

        void Move(int direction, int count = 1)
        {
            for (int i = 0; i < count; i++) {
                int turn = app.Turn;
                app.Act(direction);
                if (!app.Ready || app.Turn != turn + 1) throw new Exception("Lost control on turn " + turn);
            }
        }

        void Refresh()
        {
            using var refresh = new SeededEngine(1329);
            Move(wait);
        }

        Panel Ground()
        {
            var action = app.Open(new("", Command.Actions), false).Choices.Single(c => c.Command == Command.Ground);
            return app.Open(action, false);
        }

        void Buy(string sign, int price)
        {
            int turn = app.Turn, before = hero.Money;
            var shop = Ground();
            var offer = shop.Choices.Single(c => c.Command == Command.Buy &&
                game.FindEntity(c.Id) is NWR.Items.Item item && item.Entry.Sign == sign);
            if (!offer.Label.Contains($"· {price} gold ·") || !app.Perform(offer) || hero.Money != before ||
                hero.FindItem(sign)?.Owner != hero || app.Turn != turn)
                throw new Exception("Incorrect credit purchase for " + sign);
            var pay = Ground().Choices.Single(c => c.Command == Command.Pay);
            if (pay.Label != $"Pay {price} gold" || !app.Perform(pay) || hero.Money != before - price ||
                app.Turn != turn || Ground().Choices.Any(c => c.Command == Command.Pay))
                throw new Exception("Wrong settlement for " + sign);
            Console.WriteLine($"Paid {price} gold for {sign} on turn {turn}, {hero.Money} left");
        }

        Choice Option(string sign, Command command)
        {
            var item = hero.FindItem(sign);
            var pack = app.Open(new("", Command.Inventory), false);
            var details = app.Open(pack.Choices.Single(c => c.Command == Command.Item && c.Id == item.UID), false);
            return details.Choices.Single(c => c.Command == command);
        }

        void Commit(Choice choice)
        {
            int turn = app.Turn;
            if (!app.Perform(choice) || app.Turn != turn + 1 || !app.Ready)
                throw new Exception("Failed to commit " + choice.Label);
        }

        At(GlobalVars.Land_Village, 103, "48, 8");
        if (hero.Money != 2000 || hero.Entry.Sign != "Blacksmith") throw new Exception("Expected a Blacksmith with the full starting purse");
        using (new SeededEngine(1)) {
            Buy("PickAxe", 480);
            Move(ne);
            Refresh();
        }
        using (new SeededEngine(238)) {
            Move(wait); Move(east); Move(se, 4);
            Buy("Scroll_Recall", 600);
            Buy("Scroll_Blessing", 600);
            Move(sw);
            Refresh();
            using (new SeededEngine(35)) {
                Move(wait); Move(ne);
                Buy("Scroll_Traveling", 258);
            }
        }
        At(GlobalVars.Land_Village, 115, "54, 11");
        var travel = hero.FindItem("Scroll_Traveling");
        var targets = app.Open(Option("Scroll_Blessing", Command.AimBlessing), false);
        Commit(targets.Choices.Single(c => c.Command == Command.Bless && c.Target == travel.UID));
        if (travel.State != ItemState.is_Blessed) throw new Exception("Traveling was not blessed");

        using var trip = new SeededEngine(6);
        Commit(Option("Scroll_Traveling", Command.Read));
        At(GlobalVars.Land_Crossroads, 117, "65, 10");
        Move(sw, 4); Move(nw); Move(sw, 2); Move(nw); Move(west); Move(sw); Move(nw); Move(north);
        Move(nw, 2); Move(sw, 2); Move(nw, 3); Move(sw); Move(west); Move(sw); Move(nw, 2);
        Move(sw); Move(nw, 5);
        At(GlobalVars.Land_Crossroads, 147, "36, 6");
        if (hero.CurrentField.GetTile(37, 7).BackBase != PlaceID.pid_cr_r) throw new Exception("Missing red exit");
        Move(se);

        At(GlobalVars.Land_Wasteland, 148, "60, 10");
        Move(west, 7); Move(sw); Move(west, 16); Move(nw, 2); Move(west); Move(nw);
        At(GlobalVars.Land_Wasteland, 176, "32, 8");
        var peak = hero.CurrentField.GetTile(33, 8);
        var treasure = hero.CurrentField.FindItem(33, 8) as NWR.Items.Item;
        if (peak.ForeBase != PlaceID.pid_Vulcan || treasure?.Entry.Sign != "WarVest")
            throw new Exception("Expected the generated War Vest on the volcano");
        var compass = app.Open(Option("PickAxe", Command.AimPick), false);
        Commit(compass.Choices.Single(c => c.Label == "→  East"));
        Move(east);
        Commit(Ground().Choices.Single(c => c.Command == Command.PickUp && c.Id == treasure.UID));
        Commit(Option("Scroll_Recall", Command.Read));
        At(GlobalVars.Land_Village, 180, "28, 14");
        app.Restore(app.Checkpoint());
        At(GlobalVars.Land_Village, 180, "28, 14");
        if (hero.Money != 62 || hero.FindItem("WarVest")?.Owner != hero || hero.FindItem("PickAxe")?.Owner != hero ||
            hero.FindItem("Scroll_Recall") != null || hero.FindItem("Scroll_Blessing") != null ||
            hero.FindItem("Scroll_Traveling") != null)
            throw new Exception("Incorrect cargo or purse after Recall and reload");
        Console.WriteLine("OK  Blacksmith paid 1938 gold and returned with the War Vest on turn 180");
    }
}
