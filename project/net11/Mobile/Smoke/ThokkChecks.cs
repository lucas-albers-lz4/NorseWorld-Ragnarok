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
internal sealed partial class ThokkChecks(Midgard app)
{
    public static void Run(string root)
    {
        using var seed = new SeededEngine(57);
        byte[] victory;
        int won;
        using (var app = new Midgard(root)) {
            using var route = VikingReplay.AfterStartup();
            var replay = new ThokkChecks(app);
            replay.Capture();
            replay.DeliverHorn();
            won = app.Turn;
            victory = app.Checkpoint();
        }
        using var resumed = new Midgard(root, victory);
        new ThokkChecks(resumed).CheckVictory(won);
        Console.WriteLine($"OK  Victory on turn {won} still visible after restarting");
    }

    readonly TouchRoute touch = new(app);
    NWGameSpace game => GlobalVars.nwrGame;
    Player hero => game.Player;

    void Capture()
    {
        const string sign = "Ring_SoulTrapping";
        var home = hero.CurrentField.GetLayerTileCoords(hero.Location);
        var thokk = game.FindCreature(GlobalVars.cid_Thokk);
        touch.At(GlobalVars.Land_Village, 0, "33, 11");
        if (hero.Entry.Sign != "Viking" || !hero.FindItem("Mace").InUse || !hero.FindItem("LeatherArmor").InUse ||
            !hero.FindItem(sign).InUse || hero.FindItem(sign).Bonus != 0 ||
            thokk.CurrentField != game.GetField(GlobalVars.Layer_Midgard, 4, 4))
            throw new Exception("Expected the slot 8 Viking and original Thokk");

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
        if (app.Turn != VikingReplay.Capture) throw new Exception("Unexpected Capture turn " + app.Turn);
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
        if (app.Turn != VikingReplay.Home) throw new Exception("Unexpected Home turn " + app.Turn);
        // Seed before restoring so the village's next stock rotation is repeatable.
        using var village = new SeededEngine(3);
        app.Restore(app.Checkpoint());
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
        if (app.Turn != VikingReplay.Mead) throw new Exception("Unexpected Mead turn " + app.Turn);
        Deliver();
    }

    void Step(int dir) => touch.Move(dir == Directions.DtNone ? 4 :
        4 + Directions.Data[dir].DX + 3 * Directions.Data[dir].DY);

    void Drink(string name) => touch.Commit(touch.Option("Potion_" + name, Command.Use));

    void Walk(int x, int y)
    {
        var goal = new ExtPoint(x, y);
        int turn = app.Turn;
        while (!hero.Location.Equals(goal)) {
            var next = hero.GetStep(goal);
            if (next.IsEmpty || app.Turn - turn >= 90) throw new Exception("No route to " + goal);
            Step(Directions.GetDirByCoords(hero.PosX, hero.PosY, next.X, next.Y));
        }
    }

    Item Take(string sign, int x, int y, Item? expected = null)
    {
        Walk(x, y);
        var choice = touch.Ground().Choices.Single(c => c.Command == Command.PickUp &&
            game.FindEntity(c.Id) is Item item && item.Entry.Sign == sign && (expected == null || item == expected));
        var supply = (Item)game.FindEntity(choice.Id);
        touch.Commit(choice);
        if (supply.Owner != hero) throw new Exception("Could not collect " + sign);
        return supply;
    }

    void Deliver()
    {
        using var hunt = new SeededEngine(58);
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
                    Step(Directions.GetDirByCoords(hero.PosX, hero.PosY, kobold.PosX, kobold.PosY));
                else touch.Move(4);
            } else Step(FieldPlay.ForestStep(hero, kobold, askPassage: false));
        }
        if (kobold.State != CreatureState.Dead || kobold.LastAttacker != hero || scroll.Owner != forest ||
            Take("Scroll_Traveling", scroll.PosX, scroll.PosY) != scroll) throw new Exception("Missing Kobold loot");
        Console.WriteLine($"Collected the Kobold’s Traveling scroll on turn {app.Turn}");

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
        Stairs();
        if (app.Turn != VikingReplay.Fortress) throw new Exception("Unexpected Fortress turn " + app.Turn);
        if (hero.LayerID != GlobalVars.Layer_GodsFortress) throw new Exception("Missed the fortress");
        Console.WriteLine($"Reached the fortress on turn {app.Turn}");

        Take("Scroll_Traveling", 35, 14);
        Walk(37, 5);
        Walk(47, 5);
        Take("Potion_Curing", 44, 14);
        Walk(47, 5);
        Walk(60, 5);
        var wand = Take("Wand_Wishing", 56, 16);
        foreach (string name in new[] { "ring of insulation", "mead", "potion of invulnerability" })
            Wish(wand, name);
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
        if (app.Turn != VikingReplay.Balder) throw new Exception("Unexpected Balder turn " + app.Turn);

        CheckDelivery(delivered);
        app.Restore(app.Checkpoint());
        CheckDelivery(delivered);
        Console.WriteLine($"OK  Hela holds Thokk’s ring and Balder is free on turn {delivered} after reload");
        DeliverMimming();
    }

    void CheckDelivery(int turn, bool returned = false, int coins = 940)
    {
        int id = GlobalVars.iid_SoulTrapping_Ring;
        var hela = game.FindCreature(GlobalVars.cid_Hela);
        var balder = game.FindCreature(GlobalVars.cid_Balder);
        var quest = Enumerable.Range(0, game.QuestsCount).Select(game.GetQuest).OfType<MainQuest>()
            .Single(q => q.ArtefactID == id);
        var ring = Enumerable.Range(0, hela.Items.Count).Select(i => hela.Items[i]).Single(i => i.CLSID == id);
        if (!app.Ready || (!returned && hero.CurrentField != hela.CurrentField) || app.Turn != turn || hero.Confused ||
            hero.Money != coins || hero.FindItem("Wand_Wishing")?.Bonus != (returned ? 0 : 1) || hero.Items.FindByCLSID(id) != null ||
            ring.Count != 1 || ring.Owner != hela || ring.Bonus != GlobalVars.cid_Thokk ||
            !quest.IsComplete || quest.Stage != QuestItemState.Completed ||
            game.CheckQuestItem(id, GlobalVars.cid_Hela) != QuestItemState.Completed ||
            balder?.CurrentField != game.GetField(GlobalVars.Layer_Asgard, 1, 0))
            throw new Exception("Hela's exchange or Balder's release failed");
    }

    void Wish(Item wand, string name)
    {
        int turn = app.Turn, charges = wand.Bonus;
        // The fortress has another wishing wand. Select the charged one by UID.
        var pack = app.Open(new("", Command.Inventory), false);
        var details = app.Open(pack.Choices.Single(c => c.Command == Command.Item && c.Id == wand.UID), false);
        var prompt = app.Open(details.Choices.Single(c => c.Command == Command.EnterWish), false);
        if (!app.Perform(prompt.Choices.Single(c => c.Command == Command.Wish), name) ||
            app.Turn != turn + 1 || wand.Bonus != charges - 1)
            throw new Exception("Failed wish " + name);
    }

    void Play(int land)
    {
        var panel = app.Open(touch.Option("GlassOcarina", Command.AimOcarina), false);
        touch.Commit(panel.Choices.Single(c => c.Command == Command.PlayOcarina && c.Target == land));
        if (land > 0 && hero.CurrentField.LandID != land) throw new Exception("Unexpected Ocarina land");
    }

    void DeliverMimming()
    {
        using var route = new SeededEngine(58);
        Wish(hero.FindItem("Wand_Wishing"), "glass ocarina");
        // Pin the untrained landing and its first monster turn separately.
        using (new SeededEngine(4)) Play(-1);
        if (hero.LayerID != GlobalVars.Layer_Niflheim || hero.GetAbility(AbilityID.Ab_MusicalAcuity) != 1)
            throw new Exception("Untrained Ocarina");
        using (new SeededEngine(43)) Play(GlobalVars.Land_GodsFortress);
        Prepare();
        var sword = RecoverMimming();
        using (new SeededEngine(47)) Play(GlobalVars.Land_Valhalla);
        var freyr = game.FindCreature(GlobalVars.cid_Freyr);
        Approach(freyr, sword);
        int startFreyr = app.Turn;
        while (game.TimeStop && app.Turn - startFreyr < 80) touch.Move(4);
        if (hero.FindItem("Mimming") != null) touch.Move(4);
        if (freyr.FindItem("Mimming") != sword) throw new Exception("Freyr did not receive Mimming");
        Console.WriteLine($"Freyr accepted Mimming on turn {app.Turn}");
        ReturnHome(deliveries: 2);
        DeliverArm();
    }

    void Approach(NWCreature npc, Item? delivery = null, bool allowOccupied = false, int limit = 100)
    {
        int start = app.Turn;
        while (!hero.IsNear(npc.Location) && (delivery == null || delivery.Owner == hero)) {
            if (npc.CurrentField != hero.CurrentField || app.Turn - start >= limit)
                throw new Exception("Could not reach " + npc.Entry.Sign);
            var f = hero.CurrentField;
            Step(FieldPlay.Search(hero.Location, f.Width, f.Height, FieldPlay.Order,
                (x, y) => (allowOccupied || f.FindCreature(x, y) == null) && hero.CanMove(f, x, y),
                (x, y) => Math.Abs(npc.PosX - x) <= 1 && Math.Abs(npc.PosY - y) <= 1 ? 0 : -1, out _));
        }
    }

    void ReturnHome(int deliveries)
    {
        using (new SeededEngine(43)) Play(GlobalVars.Land_Village);
        Overland(2, 2, 33, 11);
        int returned = app.Turn;
        AtHome(returned, deliveries);
        app.Restore(app.Checkpoint());
        AtHome(returned, deliveries);
        Console.WriteLine($"OK  Returned home on turn {returned} with all exchanges intact after reload");
    }

    void AtHome(int returned, int deliveries)
    {
        touch.At(GlobalVars.Land_Village, returned, "33, 11");
        if (deliveries >= 3) CheckTrade();
        if (deliveries >= 4) CheckHammer();
        if (deliveries >= 5) CheckSpear(delivered: true);
        CheckDelivery(returned, returned: true, coins: deliveries >= 4 ? 1090 : 940);
        var freyr = game.FindCreature(GlobalVars.cid_Freyr);
        int id = GlobalVars.iid_Mimming;
        var sword = Enumerable.Range(0, freyr.Items.Count).Select(i => freyr.Items[i]).Single(i => i.CLSID == id);
        var quest = Enumerable.Range(0, game.QuestsCount).Select(game.GetQuest).OfType<MainQuest>()
            .Single(q => q.ArtefactID == id);
        if (sword.Owner != freyr || sword.Count != 1 || !quest.IsComplete || quest.Stage != QuestItemState.Completed ||
            game.CheckQuestItem(id, GlobalVars.cid_Freyr) != QuestItemState.Completed || game.BifrostCollapsed ||
            hero.FindItem("GlassOcarina")?.Count != 1) throw new Exception("Freyr's exchange failed");
        foreach (var sign in new[] { "Mimming", "Scroll_Knowledge", "Scroll_TimeStop", "Scroll_Blessing",
            "Potion_Phasing", "Potion_Strength" })
            if (hero.FindItem(sign) != null) throw new Exception("Unexpected remaining " + sign);
    }

    void CheckArm(QuestItemState expected)
    {
        int id = GlobalVars.iid_DwarvenArm;
        var quest = Enumerable.Range(0, game.QuestsCount).Select(game.GetQuest).OfType<MainQuest>()
            .Single(q => q.ArtefactID == id);
        if (game.CheckQuestItem(id, GlobalVars.cid_Tyr) != expected || quest.Stage != expected ||
            quest.IsComplete != (expected == QuestItemState.Completed))
            throw new Exception("Expected Dwarven Arm quest stage " + expected);
    }

    void CheckTrade()
    {
        CheckArm(QuestItemState.Completed);
        var smith = game.FindCreature(GlobalVars.cid_Eitri);
        var tyr = game.FindCreature(GlobalVars.cid_Tyr);
        void SingleOwner(NWCreature owner, string sign)
        {
            var item = Enumerable.Range(0, owner.Items.Count).Select(i => owner.Items[i]).Single(i => i.Entry.Sign == sign);
            if (item.Count != 1 || item.Owner != owner) throw new Exception("Incorrect ownership of " + sign);
        }
        SingleOwner(tyr, "DwarvenArm");
        SingleOwner(smith, "PlatinumAnvil");
        if (smith.FindItem("DwarvenArm") != null || hero.FindItem("Ring_Invisibility")?.InUse != true)
            throw new Exception("Unexpected Armory cargo");
        foreach (string sign in new[] { "DwarvenArm", "Anvil", "PlatinumAnvil", "Scroll_Recharging", "Scroll_Enchantment" })
            if (hero.FindItem(sign) != null) throw new Exception("Unexpected remaining " + sign);
    }

    void DeliverArm()
    {
        using var route = new SeededEngine(58);
        CheckArm(QuestItemState.None);
        using (new SeededEngine(43)) Play(GlobalVars.Land_GodsFortress);
        var wand = hero.FindItem("Wand_Wishing");
        Item RechargeAndWish(int x, int y, string name, string sign)
        {
            if (wand.Bonus != 0 || hero.FindItem(sign) != null) throw new Exception("Unexpected starting cargo");
            Take("Scroll_Recharging", x, y);
            ApplyScroll("Scroll_Recharging", wand);
            if (wand.Bonus != 1 || hero.FindItem("Scroll_Recharging") != null)
                throw new Exception("Expected one charge after Recharging");
            Wish(wand, name);
            var item = hero.FindItem(sign);
            if (item?.Owner != hero || item.Count != 1) throw new Exception("Missing wished " + name);
            return item;
        }

        var payment = RechargeAndWish(35, 14, "platinum anvil", "PlatinumAnvil");
        var ring = RechargeAndWish(36, 15, "ring of invisibility", "Ring_Invisibility");
        touch.Commit(touch.Option("Ring_Invisibility", Command.Equip));
        if (!ring.InUse) throw new Exception("Failed to wear the wished ring");
        Walk(37, 5);
        Walk(47, 5);
        Take("Potion_Phasing", 45, 14);
        using (new SeededEngine(123)) Play(GlobalVars.Land_Forest);
        if (hero.CurrentField != game.GetField(GlobalVars.Layer_Midgard, 4, 4) ||
            hero.GetAbility(AbilityID.Ab_Levitation) != 1) throw new Exception("Unexpected forest return");
        Overland(4, 5, 23, 17);
        touch.Move(7);
        foreach (int key in new[] { 7, 7, 8, 5, 8 }) touch.Move(key);
        if (hero.CurrentField != game.GetField(GlobalVars.Layer_Midgard, 4, 6) ||
            hero.CanMove(hero.CurrentField, 27, 5)) throw new Exception("Expected the Armory wall");
        Drink("Phasing");
        touch.Move(8, 3);
        if (!hero.Location.Equals(29, 7)) throw new Exception("Missed the Armory stairs");
        Stairs();
        touch.Move(4, hero.Effects.FindEffectByID(EffectID.eid_Phase).Duration);
        var arm = Exchange(payment);

        using (new SeededEngine(47)) Play(GlobalVars.Land_Valhalla);
        var tyr = game.FindCreature(GlobalVars.cid_Tyr);
        Approach(tyr, arm);
        if (arm.Owner == hero) touch.Move(4);
        if (tyr.FindItem("DwarvenArm") != arm) throw new Exception("Tyr did not receive the traded arm");
        Console.WriteLine($"Tyr accepted the Dwarven Arm on turn {app.Turn}");
        ReturnHome(deliveries: 3);
        DeliverHammer();
    }

    Item Exchange(Item payment)
    {
        var smith = game.FindCreature(GlobalVars.cid_Eitri);
        Approach(smith);
        var arm = smith.FindItem("DwarvenArm");
        int turn = app.Turn;
        Panel Open(Choice choice) => app.Open(choice, false);
        var talk = Open(new("", Command.Actions)).Choices.Single(c => c.Command == Command.Talk);
        var speaker = Open(talk).Choices.Single(c => c.Id == smith.UID);
        var offer = Open(Open(speaker).Choices.Single());
        Open(offer.Choices.First(c => c.Command == Command.Topic));
        if (app.Turn != turn || payment.Owner != smith || smith.FindItem("PlatinumAnvil") != payment ||
            arm.Owner != hero || hero.FindItem("DwarvenArm") != arm) throw new Exception("Eitri trade failed");
        CheckArm(QuestItemState.Founded);
        Console.WriteLine($"Traded the platinum anvil for the Dwarven Arm on turn {turn}");
        return arm;
    }

    void ApplyScroll(string source, Item item)
    {
        var options = app.Open(touch.Option(source, Command.AimItemScroll), false);
        touch.Commit(options.Choices.Single(c => c.Command == Command.ApplyItemScroll && c.Target == item.UID));
    }

    void Prepare()
    {
        void Bless(Item item)
        {
            ApplyScroll("Scroll_Blessing", item);
            if (item.State != ItemState.is_Blessed) throw new Exception("Blessing failed");
        }
        Take("Scroll_Knowledge", 33, 14);
        var stop = Take("Scroll_TimeStop", 33, 14);
        Take("Scroll_Blessing", 35, 14);
        Bless(stop);
        var items = hero.CurrentField.Items;
        IEnumerable<Item> Supplies(string sign) => Enumerable.Range(0, items.Count).Select(i => items[i])
            .Where(i => i.Entry.Sign == sign);
        var blessings = Supplies("Scroll_Blessing").Take(6).ToArray();
        var strength = Supplies("Potion_Strength").Take(6).ToArray();
        if (strength.Length != 6 || blessings.Length != 6) throw new Exception("Missing fortress supplies");
        foreach (var item in blessings) Take(item.Entry.Sign, item.PosX, item.PosY, item);
        Walk(37, 5);
        Walk(47, 5);
        Take("Potion_Phasing", 44, 15, Supplies("Potion_Phasing").First(i => i.PosX == 44 && i.PosY == 15));
        int original = hero.Strength;
        foreach (var item in strength) {
            var potion = Take(item.Entry.Sign, item.PosX, item.PosY, item);
            Bless(potion);
            Drink("Strength");
        }
        if (hero.Strength <= original) throw new Exception("No Strength gain");
        using (new SeededEngine(28)) touch.Commit(touch.Option("Scroll_Knowledge", Command.Read));
        if (hero.GetAbility(AbilityID.Ab_Levitation) != 1) throw new Exception("Levitation lesson missing");

    }

    void Overland(int fx, int fy, int x, int y)
    {
        var goal = game.GetField(GlobalVars.Layer_Midgard, fx, fy).GetLayerTileCoords(x, y);
        int first = app.Turn;
        while (!hero.CurrentField.GetLayerTileCoords(hero.Location).Equals(goal)) {
            if (app.Turn - first > 170) throw new Exception("Overland stalled at " + app.Position);
            Step(FieldPlay.StepTowards(hero, goal, askPassage: hero.CurrentField.LandID == GlobalVars.Land_Village));
        }
    }

    Item RecoverMimming()
    {
        using (new SeededEngine(123)) Play(GlobalVars.Land_Forest);
        var castle = game.GetField(GlobalVars.Layer_Midgard, 5, 5);
        Overland(4, 4, 74, 16);
        Overland(5, 4, 28, 16);
        touch.Commit(touch.Option("Scroll_TimeStop", Command.Read));
        Overland(5, 5, 47, 9);
        Drink("Phasing");
        touch.Move(7, 3);
        touch.Move(4, hero.Effects.FindEffectByID(EffectID.eid_Phase).Duration);
        var gymir = game.FindCreature(GlobalVars.cid_Gymir);
        var sword = gymir.FindItem("Mimming");
        int start = app.Turn;
        while (gymir.State == CreatureState.Alive) {
            if (app.Turn - start > 90 || !game.TimeStop || castle.FindCreature(47, 13) != gymir)
                throw new Exception("Lost control of the duel at " + app.Turn);
            var actions = app.Open(new("", Command.Actions), false);
            var targets = app.Open(actions.Choices.Single(c => c.Command == Command.Melee), false);
            var target = targets.Choices.Single(c => c.Id == gymir.UID);
            touch.Commit(app.Open(target, false).Choices.Single(c => c.Command == Command.Attack));
        }
        if (gymir.State != CreatureState.Dead || gymir.LastAttacker != hero || sword.Owner != castle)
            throw new Exception("Expected Gymir's dropped sword after the duel");
        touch.Move(7);
        if (Take("Mimming", 47, 13) != sword) throw new Exception("Wrong Mimming");
        Console.WriteLine($"Collected Mimming on turn {app.Turn} after {app.Turn - start - 2} swings");
        return sword;
    }
}
