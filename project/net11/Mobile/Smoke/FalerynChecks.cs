using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Mobile;
using NWR.Tests.Integration;

internal static class FalerynChecks
{
    public static void Run(string root)
    {
        using var app = new Midgard(root);
        var game = GlobalVars.nwrGame;
        var hero = game.Player;
        // Keep the guard from collecting dropped equipment during the check.
        var guard = (NWCreature)hero.CurrentField.FindCreature(hero.PosX + 1, hero.PosY);
        guard.AddEffect(EffectID.eid_Paralysis, ItemState.is_Normal, EffectAction.ea_Persistent, 50, "");
        var wand = TestWorld.SpawnItem(hero, "Wand_Restoration", 1, true);
        wand.State = ItemState.is_Normal;
        wand.Bonus = 2;
        var meal = TestWorld.SpawnItem(hero, "DeadBody", 1, true);
        meal.State = ItemState.is_Normal;
        var body = new NWCreature(game, null);
        body.InitEx(game.FindDataEntry("Faleryn").GUID, true, false);
        body.State = CreatureState.Dead;
        body.Turn = -10;
        meal.Contents.Add(body);

        Choice[] Inventory() => app.Open(new("", Command.Inventory), false).Choices;
        Choice[] Ground() => app.Open(Inventory().Single(c => c.Command == Command.Ground), false).Choices;
        Choice InPack(string sign, Command action)
        {
            var item = game.Player.FindItem(sign);
            var entry = Inventory().Single(c => c.Command == Command.Item && c.Id == item.UID);
            return app.Open(entry, false).Choices.Single(c => c.Command == action);
        }

        var start = app.Checkpoint();
        if (Environment.GetEnvironmentVariable("MIDGARD_FALERYN_FIXTURE") is string path)
            File.WriteAllBytes(path, start);
        var eat = InPack("DeadBody", Command.EatBody);
        if (eat.Label != "Eat" || app.Perform(new("", Command.Use, meal.UID)) || app.Turn != 0 ||
            !app.Perform(eat) || app.Turn != 1 || hero.Entry.Sign != "Faleryn" || !hero.RestrictedForm ||
            hero.Items.Count != 0 || app.Perform(eat))
            throw new Exception("Packed Faleryn meal did not transform and drop inventory exactly once");

        var restore = Ground().Single(c => c.Command == Command.RestoreGround);
        app.Restore(app.Checkpoint());
        hero = game.Player;
        wand = (Item)hero.CurrentField.Items.FindByCLSID(game.FindDataEntry("Wand_Restoration").GUID);
        if (app.Perform(restore) || hero.CurrentField.Items.FindByCLSID(GlobalVars.iid_DeadBody) != null ||
            !hero.RestrictedForm || app.Turn != 1 || wand.Bonus != 2)
            throw new Exception("Faleryn reload restored a meal or accepted a stale selection");
        restore = Ground().Single(c => c.Command == Command.RestoreGround);
        wand.Bonus = 0;
        if (app.Perform(restore) || Ground().Any(c => c.Command == Command.RestoreGround))
            throw new Exception("Empty restoration wand offered on the floor");
        wand.Bonus = 2;
        wand.SetPos(hero.PosX + 1, hero.PosY);
        if (app.Perform(restore) || Ground().Any(c => c.Command == Command.RestoreGround))
            throw new Exception("Remote restoration wand offered on the floor");
        wand.SetPos(hero.PosX, hero.PosY);
        if (app.Turn != 1 || !app.Perform(Ground().Single(c => c.Command == Command.RestoreGround)) ||
            app.Turn != 2 || hero.Entry.Sign != "Viking" || wand.Bonus != 1 || wand.Owner != hero.CurrentField ||
            Ground().Any(c => c.Command == Command.RestoreGround))
            throw new Exception("Ground restoration did not spend one charge in place");

        app.Restore(start);
        if (!app.Perform(InPack("Wand_Restoration", Command.Equip)) ||
            !app.Perform(InPack("DeadBody", Command.Drop)))
            throw new Exception("Faleryn ground meal setup failed");
        var floorMeal = Ground().Single(c => c.Command == Command.EatBody);
        if (!floorMeal.Label.StartsWith("Eat · ") || !Ground().Any(c => c.Command == Command.PickUp && c.Id == floorMeal.Id) ||
            !app.Perform(floorMeal) || app.Turn != 3 || game.Player.Entry.Sign != "Faleryn" || app.Perform(floorMeal))
            throw new Exception("Ground meal must offer both pickup and direct eating");
        app.Restore(app.Checkpoint());
        if (!app.Perform(InPack("Wand_Restoration", Command.Use)) || app.Turn != 4 ||
            game.Player.Entry.Sign != "Viking" || game.Player.FindItem("Wand_Restoration").Bonus != 1)
            throw new Exception("Wielded wand could not restore Faleryn after reload");
        Console.WriteLine("OK  Faleryn meals and restoration in hand or on the ground after reload");
    }
}
