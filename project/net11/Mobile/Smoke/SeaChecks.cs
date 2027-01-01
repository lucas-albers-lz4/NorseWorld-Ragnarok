using NWR.Game;
using NWR.Game.Types;
using NWR.Mobile;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Integration;
using ZRLib.Core;

// Replay either generated village exported by SeaArtifactTests.
internal static class SeaChecks
{
    public static void Run(string root, byte[] start, bool retreat)
    {
        using var seed = new SeededEngine(71);
        using var app = new Midgard(root, start);
        var touch = new TouchRoute(app);
        var game = GlobalVars.nwrGame;
        var hero = game.Player;
        const int nw = 0, ne = 2, wait = 4, east = 5, sw = 6, south = 7, se = 8;

        void Walk(int fieldX, int fieldY, int x, int y)
        {
            var goal = game.GetField(GlobalVars.Layer_Midgard, fieldX, fieldY).GetLayerTileCoords(x, y);
            int startTurn = app.Turn;
            while (!hero.CurrentField.GetLayerTileCoords(hero.Location).Equals(goal)) {
                if (app.Turn - startTurn >= 250) throw new Exception("Stalled at " + app.Position);
                int dir = FieldPlay.StepTowards(hero, goal, askPassage: true);
                touch.Move(dir == Directions.DtNone ? wait : 4 + Directions.Data[dir].DX + 3 * Directions.Data[dir].DY);
            }
        }

        void Collect(string sign)
        {
            touch.Commit(touch.Ground().Choices.Single(c => c.Command == Command.PickUp &&
                game.FindEntity(c.Id) is NWR.Items.Item item && item.Entry.Sign == sign));
        }

        void CheckCargo(bool sailing)
        {
            if (!app.Ready || hero.Sail != sailing || game.TimeStop) throw new Exception("Unexpected sailing state");
            var sea = game.GetField(GlobalVars.Layer_Midgard, 5, 7);
            foreach (string name in new[] { "Skidbladnir", "Amulet_Might" }) {
                var item = hero.FindItem(name);
                int count = 0;
                for (int i = 0; i < hero.Items.Count; i++)
                    if (hero.Items[i].Entry.Sign == name) count += hero.Items[i].Count;
                if (count != 1 || item?.Owner != hero || sea.Items.FindByCLSID(item.CLSID) != null)
                    throw new Exception("Lost or duplicated " + name);
            }
        }

        using (new SeededEngine(11)) {
            touch.At(GlobalVars.Land_Village, 0, "38, 11");
            if (hero.Entry.Sign != "Blacksmith" || hero.Money != 2000)
                throw new Exception("Expected the original Blacksmith and starting purse");
            touch.Commit(touch.Option("Ring_SoulTrapping", Command.Remove));
            // Wait for stock in the village, then walk to the counter.
            touch.Move(wait, 40);
            touch.Move(east, 5); touch.Move(wait); touch.Move(east, 4); touch.Move(wait);
            touch.Move(se, 2); touch.Move(east, 2); touch.Move(wait); touch.Move(east);
            touch.Move(ne); touch.Move(wait); touch.Move(ne, 3);
            touch.At(GlobalVars.Land_Village, 63, "56, 9");
            touch.Buy("Ring_Invisibility", 840);
            touch.Commit(touch.Option("Ring_Invisibility", Command.Equip));
        }
        if (hero.Money != 1160 || !hero.FindItem("Ring_Invisibility").InUse ||
            hero.FindItem("Skidbladnir") != null || hero.GetAbility(AbilityID.Ab_Swimming) != 0)
            throw new Exception("Unexpected voyage supplies");

        // Identify the generated treasure before combat can add floor drops.
        var destination = game.GetField(GlobalVars.Layer_Midgard, 5, 7);
        var relic = Enumerable.Range(0, destination.Items.Count).Select(i => destination.Items[i])
            .Single(item => destination.GetTile(item.PosX, item.PosY).BackBase == PlaceID.pid_Water);
        string treasure = relic.Entry.Sign;
        using var route = new SeededEngine(105);
        Walk(4, 4, retreat ? 41 : 4, 14);
        touch.Move(east);
        if (retreat) {
            Retreat(app, touch, treasure);
            return;
        }
        if (treasure != "Amulet_Might") throw new Exception("Expected the Amulet of Might");
        touch.At(GlobalVars.Land_SlaeterSea, 172, "23, 6");
        touch.Move(east, 3);
        Collect("Skidbladnir");
        var compass = app.Open(touch.Option("Skidbladnir", Command.AimShip), false);
        touch.Commit(compass.Choices.Single(c => c.Command == Command.LaunchShip && c.Target == se));
        touch.At(GlobalVars.Land_SlaeterSea, 177, "27, 7");
        if (!hero.Sail) throw new Exception("Did not launch from the island");
        touch.Move(south);
        touch.Move(sw, 3);
        if (!hero.Sail || hero.CurrentField.GetTile(24, 11).BackBase != PlaceID.pid_Water)
            throw new Exception("Expected the amulet on open water");
        Collect("Amulet_Might");
        int sailing = app.Turn;
        CheckCargo(true);
        app.Restore(app.Checkpoint());
        hero = game.Player;
        touch.At(GlobalVars.Land_SlaeterSea, 182, "24, 11");
        CheckCargo(true);
        touch.Move(ne, 2);
        touch.Move(nw, 3);
        if (hero.CurrentField != game.GetField(GlobalVars.Layer_Midgard, 4, 4) || app.Position != "5, 14")
            throw new Exception("Expected the return vortex in the forest");
        CheckCargo(false);
        Walk(2, 3, 70, 0);
        using var homeward = new SeededEngine(63);
        Walk(2, 2, 57, 12);
        int returned = app.Turn;
        app.Restore(app.Checkpoint());
        hero = game.Player;
        touch.At(GlobalVars.Land_Village, returned, "57, 12");
        CheckCargo(false);
        Compare("MIDGARD_SEA_RESULT", treasure, sailing, returned, hero.Money);
        Console.WriteLine($"OK  Recovered Amulet_Might afloat on turn {sailing}, back with Skidbladnir on turn {returned}");
    }

    static void Compare(string variable, string relic, int milestone, int returned, int gold)
    {
        if (Environment.GetEnvironmentVariable(variable) is not string path) return;
        string expected = File.ReadAllText(path);
        string actual = $"{relic} {milestone} {returned} {gold}";
        if (expected != actual) throw new Exception($"Engine sea trip {expected}, touch {actual}");
        Console.WriteLine($"OK  Sea trip matched the engine after reload: {actual}");
    }

    private static void Retreat(Midgard app, TouchRoute touch, string treasure)
    {
        var game = GlobalVars.nwrGame;
        var hero = game.Player;
        var sea = hero.CurrentField;
        int arrived = app.Turn;
        touch.At(GlobalVars.Land_SlaeterSea, arrived, "4, 7");
        var ship = sea.Items.FindByCLSID(GlobalVars.iid_Skidbladnir);
        if (ship == null || !ship.Location.Equals(26, 6) || hero.Sail || hero.InWater || game.TimeStop)
            throw new Exception("Expected a dry landing away from Skidbladnir");
        if (FieldPlay.Search(hero.Location, sea.Width, sea.Height, FieldPlay.Order,
            (x, y) => hero.CanMove(sea, x, y), (x, y) => ship.Location.Equals(x, y) ? 0 : -1, out _) != Directions.DtNone)
            throw new Exception("Unexpected walking route to Skidbladnir");

        app.Restore(app.Checkpoint());
        touch.At(GlobalVars.Land_SlaeterSea, arrived, "4, 7");
        touch.Move(5); // East off the vortex, then west to return.
        touch.At(GlobalVars.Land_SlaeterSea, arrived + 1, "5, 7");
        touch.Move(3);
        app.Restore(app.Checkpoint());
        hero = game.Player;
        touch.At(GlobalVars.Land_Forest, arrived + 2, "42, 14");
        if (hero.CurrentField != game.GetField(GlobalVars.Layer_Midgard, 4, 4) ||
            !hero.FindItem("Ring_Invisibility").InUse || hero.FindItem("Skidbladnir") != null ||
            hero.FindItem(treasure) != null || sea.Items.FindByCLSID(GlobalVars.iid_Skidbladnir) == null ||
            sea.Items.FindByCLSID(game.FindDataEntry(treasure).GUID) == null)
            throw new Exception("Incorrect destination or cargo after retreat");
        Compare("MIDGARD_SEA_RETREAT_RESULT", treasure, arrived, app.Turn, hero.Money);
        Console.WriteLine($"OK  Landed on a separate island on turn {arrived}, returned to the forest on {app.Turn}");
    }
}
