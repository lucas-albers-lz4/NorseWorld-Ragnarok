using NWR.Game;
using NWR.Items;
using NWR.Mobile;
using NWR.Tests.Integration;

internal static class ShootingChecks
{
    public static void Run(string root)
    {
        using var app = new Midgard(root);
        var hero = GlobalVars.nwrGame.Player;
        var knife = TestWorld.SpawnItem(hero, "FlintKnife", 1, true);
        var gem = TestWorld.SpawnItem(hero, "BlackGem", 1, true);

        void Change(Item item, Command command)
        {
            var entry = app.Open(new("", Command.Inventory), false).Choices
                .Single(c => c.Command == Command.Item && c.Id == item.UID);
            var action = app.Open(entry, false).Choices.Single(c => c.Command == command);
            if (!app.Perform(action)) throw new Exception($"Failed to {command} {item.Entry.Sign}");
        }

        Choice AimWest()
        {
            var aim = app.Open(new("", Command.Actions), false).Choices.Single(c => c.Command == Command.Shoot);
            return app.Open(aim, false).Choices.Single(c => c.Command == Command.Fire && c.Target == 3);
        }

        if (app.Open(new("", Command.Shoot), false).Choices.Length != 0 ||
            app.Perform(new("", Command.Fire, 0, 3)) || app.Turn != 0)
            throw new Exception("A mace cannot fire");
        Change(hero.PrimaryWeapon, Command.Remove);
        Change(knife, Command.Equip);
        var stale = AimWest();
        Change(knife, Command.Remove);
        Change(gem, Command.Equip);
        int turn = app.Turn;
        if (app.Perform(stale) || app.Turn != turn || hero.PrimaryWeapon != gem || hero.Items.IndexOf(gem) < 0)
            throw new Exception($"Stale knife shot after equipping gem, turn {turn} to {app.Turn}, gem in pack {hero.Items.IndexOf(gem) >= 0}");
        if (!app.Perform(AimWest()) || app.Turn != turn + 1 || hero.Items.IndexOf(gem) >= 0)
            throw new Exception("Fresh gem throw failed");
        var bow = TestWorld.SpawnItem(hero, "LongBow", 1, true);
        var arrows = TestWorld.SpawnItem(hero, "Arrow", 3, true);
        var shield = hero.FindItem("Shield_1");
        if (shield?.InUse == true) Change(shield, Command.Remove);
        Change(bow, Command.Equip);
        if (app.Open(new("", Command.Shoot), false).Choices.Length != 0)
            throw new Exception("Packed ammunition presented as equipped");
        Change(arrows, Command.Equip);
        var shot = AimWest();
        int before = arrows.Count;
        turn = app.Turn;
        if (!app.Perform(shot) || app.Perform(shot) || app.Turn != turn + 1 || arrows.Count != before - 1)
            throw new Exception("Equipped ammunition or repeated shot");
        var field = hero.CurrentField;
        int x = hero.PosX - 1, y = hero.PosY + 2;
        var tile = field.GetTile(x,y);
        tile.IncludeState(ZRLib.Map.BaseTile.TS_SEEN);
        field.AddCreature(x,y,GlobalVars.nwrGame.FindDataEntry("Rat").GUID);
        var aimMap = new Choice("",Command.Shoot);
        if (!app.AimOnMap(aimMap,app.Open(aimMap,false)))
            throw new Exception("Missing off-axis target");
        before = arrows.Count;
        turn = app.Turn;
        if (app.Tap(4,5) != null || !app.Aiming || arrows.Count!=before || app.Turn!=turn)
            throw new Exception("Unmarked tile accepted");
        var strike = app.Tap(4,6);
        if (strike?.Command != Command.AimedShot || !app.Perform(strike) || app.Perform(strike) ||
            arrows.Count != before-1 || app.Turn != turn+1)
            throw new Exception("Off-axis shot should spend one arrow and one turn");
        Console.WriteLine("OK  Marked off-axis shot spends one arrow and one turn");
        Console.WriteLine("OK  Stale aim cannot throw a replacement weapon");
    }
}
