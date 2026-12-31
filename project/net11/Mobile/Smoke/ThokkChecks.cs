using BSLib;
using NWR.Creatures;
using NWR.Effects;
using NWR.Items;
using NWR.Game;
using NWR.Game.Quests;
using NWR.Game.Types;
using NWR.Mobile;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

// Like ThokkRouteTests, use complete map and NPC knowledge to choose each
// direction. Only the same actions available to both touch clients advance play.
internal static class ThokkChecks
{
    public static void Run(string root)
    {
        using var seed = new SeededEngine(57);
        using var app = new Midgard(root);
        var touch = new TouchRoute(app);
        var game = GlobalVars.nwrGame;
        var hero = game.Player;
        const string sign = "Ring_SoulTrapping";
        var home = hero.CurrentField.GetLayerTileCoords(hero.Location);
        var thokk = game.FindCreature(GlobalVars.cid_Thokk);
        touch.At(GlobalVars.Land_Village, 0, "33, 11");
        if (hero.Entry.Sign != "Viking" || !hero.FindItem("Mace").InUse || !hero.FindItem("LeatherArmor").InUse ||
            !hero.FindItem(sign).InUse || hero.FindItem(sign).Bonus != 0 ||
            thokk.CurrentField != game.GetField(GlobalVars.Layer_Midgard, 4, 4))
            throw new Exception("Expected the slot 8 Viking and original Thokk");

        void Step(int dir) => touch.Move(dir == Directions.DtNone ? 4 :
            4 + Directions.Data[dir].DX + 3 * Directions.Data[dir].DY);

        int attacks = 0;
        while (thokk.State == CreatureState.Alive) {
            if (app.Turn >= 350) throw new Exception($"Could not defeat Thokk by turn {app.Turn}, attacks={attacks}");
            if (hero.CurrentField == thokk.CurrentField && hero.IsNear(thokk.Location)) {
                attacks++;
                if (attacks == 1 && Environment.GetEnvironmentVariable("MIDGARD_MELEE_FIXTURE") is string before)
                    File.WriteAllBytes(before, app.Checkpoint());
                var actions = app.Open(new("", Command.Actions), false);
                var targets = app.Open(actions.Choices.Single(c => c.Command == Command.Melee), false);
                var target = targets.Choices.Single(c => c.Id == thokk.UID);
                var strike = app.Open(target, false).Choices.Single(c => c.Command == Command.Attack);
                if (attacks == 1) Console.WriteLine($"Turn {app.Turn} at {app.Position}, {target.Label} → {strike.Label}");
                touch.Commit(strike);
            } else {
                var goal = thokk.CurrentField.GetLayerTileCoords(thokk.Location);
                Step(FieldPlay.StepTowards(hero, goal,
                    (x, y) => Math.Abs(x - goal.X) <= 1 && Math.Abs(y - goal.Y) <= 1 ? 0 : -1, askPassage: true));
            }
        }
        if (thokk.State != CreatureState.Dead || thokk.LastAttacker != hero)
            throw new Exception("The Viking did not defeat Thokk");
        int won = app.Turn;
        void Protected()
        {
            var ring = hero.FindItem(sign);
            if (!app.Ready || app.Turn != won || !game.ThokkRemovalPending ||
                app.Message != BaseLocale.GetStr(RS.rs_ThokkCaptured) || ring.Bonus != GlobalVars.cid_Thokk || !ring.InUse)
                throw new Exception("Thokk's protected prompt was lost");
        }
        Protected();
        var captured = app.Checkpoint();
        if (Environment.GetEnvironmentVariable("MIDGARD_THOKK_FIXTURE") is string after)
            File.WriteAllBytes(after, captured);
        app.Restore(captured);
        hero = game.Player;
        Protected();
        // Looking around and opening the pack must not use the protected action.
        var menu = app.Open(new("", Command.Actions), false);
        var map = app.Open(menu.Choices.Single(c => c.Command == Command.InspectMap), false);
        var info = app.Open(map.Choices.Single(c => c.Id == 5 && c.Target == 4), false);
        if (info.Title != "Terrain · " + app.Position) throw new Exception("Missing terrain inspection");
        var remove = touch.Option(sign, Command.Remove);
        Protected();
        touch.Commit(remove);
        if (game.ThokkRemovalPending || hero.FindItem(sign).InUse || hero.FindItem(sign).Bonus != GlobalVars.cid_Thokk)
            throw new Exception("Ring removal lost Thokk");
        while (!hero.CurrentField.GetLayerTileCoords(hero.Location).Equals(home)) {
            if (app.Turn - won > 600) throw new Exception("Thokk return stalled at " + app.Position);
            Step(FieldPlay.StepTowards(hero, home, askPassage: true));
        }
        int back = app.Turn;
        // Seed before restoring so the village's next stock rotation is repeatable.
        using var village = new SeededEngine(3);
        app.Restore(app.Checkpoint());
        hero = game.Player;
        touch.At(GlobalVars.Land_Village, back, "33, 11");
        var packed = hero.FindItem(sign);
        int count = 0;
        for (int i = 0; i < hero.Items.Count; i++)
            if (hero.Items[i].Entry.Sign == sign) count += hero.Items[i].Count;
        if (count != 1 || packed.Owner != hero || packed.InUse || packed.Bonus != GlobalVars.cid_Thokk ||
            game.ThokkRemovalPending || game.FindCreature(GlobalVars.cid_Balder) != null)
            throw new Exception("Expected one packed ring holding Thokk at home");
        Console.WriteLine($"OK  Captured Thokk on turn {won}, removed ring after reload, home on turn {back}");

        // Wait outside for mead, walk to the counter and settle the full debt.
        const int wait = 4, east = 5, northeast = 2;
        if (hero.Money != 1000) throw new Exception("Unexpected starting purse");
        touch.Move(wait, 76);
        touch.Move(east, 2);
        touch.Move(northeast);
        touch.Buy("Potion_Mead", 60);
        Deliver(app, touch, Step);
    }

    static void Deliver(Midgard app, TouchRoute touch, Action<int> step)
    {
        using var hunt = new SeededEngine(58);
        var game = GlobalVars.nwrGame;
        var hero = game.Player;

        void Walk(int x, int y)
        {
            var goal = new ExtPoint(x, y);
            int turn = app.Turn;
            while (!hero.Location.Equals(goal)) {
                var next = hero.GetStep(goal);
                if (next.IsEmpty || app.Turn - turn >= 90) throw new Exception("No route to " + goal);
                step(Directions.GetDirByCoords(hero.PosX, hero.PosY, next.X, next.Y));
            }
        }

        Item Take(string sign, int x, int y)
        {
            Walk(x, y);
            var choice = touch.Ground().Choices.Single(c => c.Command == Command.PickUp &&
                game.FindEntity(c.Id) is Item item && item.Entry.Sign == sign);
            var supply = (Item)game.FindEntity(choice.Id);
            touch.Commit(choice);
            if (supply.Owner != hero) throw new Exception("Could not collect " + sign);
            return supply;
        }

        var forest = game.GetField(GlobalVars.Layer_Midgard, 2, 3);
        if (forest.FindCreature(62, 3) is not NWCreature kobold || kobold.Entry.Sign != "Kobold" ||
            kobold.FindItem("Scroll_Traveling") is not Item scroll)
            throw new Exception("Expected a Kobold carrying Traveling");
        int before = app.Turn;
        while (kobold.State == CreatureState.Alive) {
            if (app.Turn - before >= 220) throw new Exception("Kobold hunt stalled");
            if (hero.CurrentField == forest && hero.IsNear(kobold.Location)) {
                // Moving into this hostile creature performs ordinary melee.
                if (hero.CanMove(forest, kobold.PosX, kobold.PosY))
                    step(Directions.GetDirByCoords(hero.PosX, hero.PosY, kobold.PosX, kobold.PosY));
                else touch.Move(4);
            } else step(FieldPlay.ForestStep(hero, kobold, askPassage: false));
        }
        if (kobold.State != CreatureState.Dead || kobold.LastAttacker != hero || scroll.Owner != forest ||
            Take("Scroll_Traveling", scroll.PosX, scroll.PosY) != scroll) throw new Exception("Missing Kobold loot");
        Console.WriteLine($"Collected the Kobold’s Traveling scroll on turn {app.Turn}");

        void Drink(string name) => touch.Commit(touch.Option("Potion_" + name, Command.Use));
        void Travel(int roll, int layer)
        {
            if (hero.Confused || hero.FindItem("Scroll_Traveling").State != ItemState.is_Normal)
                throw new Exception("Expected an ordinary scroll before drinking mead");
            Drink("Mead");
            if (!hero.Confused) throw new Exception("Expected confusion");
            using (new SeededEngine(roll)) touch.Commit(touch.Option("Scroll_Traveling", Command.Read));
            if (hero.LayerID != layer || hero.FindItem("Scroll_Traveling") != null ||
                hero.FindItem("Potion_Mead") != null) throw new Exception("Unexpected travel result");
        }

        Travel(393, GlobalVars.Layer_Asgard);
        Drink("Curing");
        if (hero.Confused) throw new Exception("Still confused in Asgard");
        Walk(40, 11);
        touch.Commit(app.Open(new("", Command.Actions), false).Choices.Single(c => c.Command == Command.Stairs));
        if (hero.LayerID != GlobalVars.Layer_GodsFortress) throw new Exception("Missed the fortress");
        Console.WriteLine($"Reached the fortress on turn {app.Turn}");

        Take("Scroll_Traveling", 35, 14);
        Walk(37, 5);
        Walk(47, 5);
        Take("Potion_Curing", 44, 14);
        Walk(47, 5);
        Walk(60, 5);
        var wand = Take("Wand_Wishing", 56, 16);
        foreach (string name in new[] { "ring of insulation", "mead", "potion of invulnerability" }) {
            int turn = app.Turn, charges = wand.Bonus;
            var prompt = app.Open(touch.Option("Wand_Wishing", Command.EnterWish), false);
            if (!app.Perform(prompt.Choices.Single(c => c.Command == Command.Wish), name) ||
                app.Turn != turn + 1 || wand.Bonus != charges - 1)
                throw new Exception("Failed wish " + name);
        }
        if (wand.Bonus != 1) throw new Exception("Fortress wand charges");
        touch.Commit(touch.Option("Ring_Insulation", Command.Equip));
        Drink("Invulnerability");
        if (hero.GetAbility(AbilityID.Resist_Cold) <= 0 ||
            hero.Effects.FindEffectByID(EffectID.eid_Invulnerable) == null)
            throw new Exception("Missing protection for Niflheim");

        Travel(368, GlobalVars.Layer_Niflheim);
        if (game.FindCreature(GlobalVars.cid_Hela).CurrentField != hero.CurrentField ||
            hero.FindItem("Ring_SoulTrapping")?.Bonus != GlobalVars.cid_Thokk ||
            game.FindCreature(GlobalVars.cid_Balder) != null)
            throw new Exception("Expected arrival with Thokk before Hela's exchange");
        Drink("Curing");
        int delivered = app.Turn;

        void CheckDelivery()
        {
            int id = GlobalVars.iid_SoulTrapping_Ring;
            var hela = game.FindCreature(GlobalVars.cid_Hela);
            var balder = game.FindCreature(GlobalVars.cid_Balder);
            var quest = Enumerable.Range(0, game.QuestsCount).Select(game.GetQuest).OfType<MainQuest>()
                .Single(q => q.ArtefactID == id);
            var ring = Enumerable.Range(0, hela.Items.Count).Select(i => hela.Items[i]).Single(i => i.CLSID == id);
            if (!app.Ready || hero.CurrentField != hela.CurrentField || app.Turn != delivered || hero.Confused ||
                hero.Money != 940 || hero.FindItem("Wand_Wishing")?.Bonus != 1 || hero.Items.FindByCLSID(id) != null ||
                ring.Count != 1 || ring.Owner != hela || ring.Bonus != GlobalVars.cid_Thokk ||
                !quest.IsComplete || quest.Stage != QuestItemState.Completed ||
                game.CheckQuestItem(id, GlobalVars.cid_Hela) != QuestItemState.Completed ||
                balder?.CurrentField != game.GetField(GlobalVars.Layer_Asgard, 1, 0))
                throw new Exception("Hela's exchange or Balder's release failed");
        }
        CheckDelivery();
        app.Restore(app.Checkpoint());
        hero = game.Player;
        CheckDelivery();
        Console.WriteLine($"OK  Hela holds Thokk’s ring and Balder is free on turn {delivered} after reload");
    }
}
