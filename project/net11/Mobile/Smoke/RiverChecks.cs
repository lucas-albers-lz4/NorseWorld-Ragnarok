using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Mobile;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

internal static class RiverChecks
{
    public static void Run(string root, byte[] start)
    {
        using var seed = new SeededEngine(71);
        using var app = new Midgard(root, start);
        var touch = new TouchRoute(app);
        WastelandChecks.BuyKit(app, touch);
        using (new SeededEngine(69))
            touch.Commit(touch.Option("Scroll_Traveling", Command.Read));
        var disks = app.Checkpoint();

        void Return(int roll, bool connected, int turn, string position, int satiety)
        {
            app.Restore(disks);
            var hero = GlobalVars.nwrGame.Player;
            touch.At(GlobalVars.Land_Crossroads, 117, "39, 12");
            using var trip = new SeededEngine(roll);
            const int nw = 0, north = 1, ne = 2, wait = 4;
            touch.Move(nw, 2); touch.Move(ne, 2);
            int exit = hero.CurrentField.GetTile(hero.PosX, hero.PosY - 1).BackBase;
            if (exit != PlaceID.pid_cr_b && exit != PlaceID.pid_cr_ba) throw new Exception("Missing blue exit");
            touch.Move(north);
            touch.At(GlobalVars.Land_VidRiver, 122, connected ? "63, 16" : "14, 17");

            var river = hero.CurrentField;
            if (hero.Field.X != 3 || hero.Field.Y != 7 || river.FindItem(34, 16) is not Item herb ||
                herb.Entry.Sign != "StrangeHerb") throw new Exception("Missing Vid River forage site");
            var goal = river.GetLayerTileCoords(herb.Location);
            if (connected) {
                using var walk = new SeededEngine(69);
                while (!hero.CurrentField.GetLayerTileCoords(hero.Location).Equals(goal)) {
                    if (app.Turn >= turn - 1) throw new Exception("Stalled on the bank at " + app.Position);
                    int dir = FieldPlay.StepTowards(hero, goal);
                    touch.Move(dir == Directions.DtNone ? wait : 4 + Directions.Data[dir].DX + 3 * Directions.Data[dir].DY);
                }
                if (herb.Owner is not NWCreature carrier || carrier.Entry.Sign != "Bandit")
                    throw new Exception("Expected a bandit to collect the herb first");
            } else {
                // Even ignoring enemies and traps, this bank has no walking route to the herb.
                const int w = StaticData.FieldWidth, h = StaticData.FieldHeight;
                var layer = river.Layer;
                int step = FieldPlay.Search(river.GetLayerTileCoords(hero.Location), layer.Width, layer.Height,
                    FieldPlay.Order, (x, y) => layer.GetField(x / w, y / h).IsValidMove(x % w, y % h, hero.Movements),
                    (x, y) => x == goal.X && y == goal.Y ? 0 : -1, out _);
                if (step != Directions.DtNone) throw new Exception("Expected an isolated bank");
            }

            touch.Commit(touch.Option("Scroll_Recall", Command.Read));
            touch.At(GlobalVars.Land_Village, turn, position);
            app.Restore(app.Checkpoint());
            hero = GlobalVars.nwrGame.Player;
            touch.At(GlobalVars.Land_Village, turn, position);
            if (hero.Satiety != satiety || hero.Money != 62 || hero.FindItem("PickAxe")?.Owner != hero ||
                hero.FindItem("Scroll_Recall") != null || hero.FindItem("Scroll_Blessing") != null ||
                hero.FindItem("Scroll_Traveling") != null || hero.FindItem("StrangeHerb") != null)
                throw new Exception("Unexpected supplies after river return and reload");
            WastelandChecks.CompareReturn(hero, "." + roll);
            Console.WriteLine($"OK  Vid River roll {roll}, returned on turn {turn} with {hero.Satiety} satiety");
        }

        Return(6, true, 166, "7, 7", 2084);
        Return(71, false, 123, "37, 10", 2127);
    }
}
