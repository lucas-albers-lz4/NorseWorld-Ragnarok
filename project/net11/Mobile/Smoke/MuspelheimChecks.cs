using BSLib;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Mobile;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

// Start in the village or at the staged fortress approach from MuspelheimRouteTests.
// Use the actual floor stock and choose the Levitation lesson by seed.
internal static class MuspelheimChecks
{
    public static void Run(string root, byte[] start, bool fromVillage)
    {
        Replay(Path.Combine(root, "direct"), start, revisit: false, fromVillage: fromVillage);
        if (!fromVillage) Replay(Path.Combine(root, "retreat"), start, revisit: true, fromVillage: false);
    }

    static void Replay(string root, byte[] start, bool revisit, bool fromVillage)
    {
        using var seed = new SeededEngine(71);
        using var app = new Midgard(root, start);
        var touch = new TouchRoute(app);
        var game = GlobalVars.nwrGame;
        var hero = game.Player;

        void Step(int dir)
        {
            if (dir == Directions.DtNone) throw new Exception("No path from " + app.Position);
            touch.Move(4 + Directions.Data[dir].DX + 3 * Directions.Data[dir].DY);
        }

        void Collect(Item item)
        {
            touch.Commit(touch.Ground().Choices.Single(c => c.Command == Command.PickUp && c.Id == item.UID));
            if (item.Owner != hero) throw new Exception("Failed to collect " + item.Entry.Sign);
        }

        void Walk(ExtPoint target)
        {
            int turn = app.Turn;
            while (!hero.Location.Equals(target)) {
                var step = hero.GetStep(target);
                if (step.IsEmpty || app.Turn - turn >= 90) throw new Exception("Cannot reach " + target);
                Step(Directions.GetDirByCoords(hero.PosX, hero.PosY, step.X, step.Y));
            }
        }

        Item Take(string sign)
        {
            var item = (Item)hero.CurrentField.Items.FindByCLSID(game.FindDataEntry(sign).GUID);
            Walk(item.Location);
            Collect(item);
            return item;
        }

        void Play(int destination)
        {
            var choices = app.Open(touch.Option("GlassOcarina", Command.AimOcarina), false).Choices;
            touch.Commit(choices.Single(c => c.Command == Command.PlayOcarina && c.Target == destination));
        }

        // Shop stock can refresh on the walk. As in VillageShop.FindSupply,
        // plan one step towards current stock or wait outside for a refresh.
        void Buy(string sign, int price, int limit)
        {
            var field = hero.CurrentField;
            for (int i = 0; i <= limit; i++) {
                var shop = Enumerable.Range(0, field.Items.Count).Select(j => field.Items[j])
                    .Where(it => it.Entry.Sign == sign && it.State == ItemState.is_Normal)
                    .Select(it => field.FindBuilding(it.PosX, it.PosY))
                    .FirstOrDefault(b => b?.Holder is NWR.Creatures.NWCreature { IsTrader: true });
                if (shop != null && shop.Area.Contains(hero.PosX, hero.PosY)) {
                    touch.Buy(sign, price);
                    return;
                }
                if (i == limit) break;
                int dir = FieldPlay.ShopDirection(hero, shop, askPassage: i > 40);
                if (dir == Directions.DtNone || dir == Directions.DtPlace) touch.Move(4);
                else Step(dir);
            }
            throw new Exception($"Could not buy {sign} by turn {app.Turn}");
        }

        if (app.Turn != 0 || hero.Entry.Sign != "Viking") throw new Exception("Expected a turn-zero Viking");
        if (fromVillage) {
            if (hero.CurrentField.LandID != GlobalVars.Land_Village || hero.Money != 1000 ||
                hero.FindItem("Potion_Mead") != null || hero.FindItem("Scroll_Traveling") != null)
                throw new Exception("Expected the village before shopping");
            using (new SeededEngine(2)) Buy("Potion_Mead", 60, 850);
            using (new SeededEngine(35)) Buy("Scroll_Traveling", 258, 850);
            using var travel = new SeededEngine(58);
            touch.Commit(touch.Option("Potion_Mead", Command.Use));
            if (!hero.Confused || hero.FindItem("Scroll_Traveling").State != ItemState.is_Normal)
                throw new Exception("Expected confusion and an ordinary Traveling scroll");
            using (new SeededEngine(393)) touch.Commit(touch.Option("Scroll_Traveling", Command.Read));
            if (hero.LayerID != GlobalVars.Layer_Asgard || hero.FindItem("Potion_Mead") != null ||
                hero.FindItem("Scroll_Traveling") != null) throw new Exception("Missed Asgard");
            touch.Commit(touch.Option("Potion_Curing", Command.Use));
            if (hero.Confused) throw new Exception("Still confused");
            Walk(new ExtPoint(40, 11));
            touch.Commit(app.Open(new("", Command.Actions), false).Choices.Single(c => c.Command == Command.Stairs));
            Console.WriteLine($"Reached the fortress on turn {app.Turn}");
        }
        using var route = new SeededEngine(69);
        if (hero.CurrentField != game.GetField(GlobalVars.Layer_GodsFortress, 0, 0) ||
            app.Position != "40, 11" ||
            hero.HasMovement(Movements.mkFly) || hero.FindItem("GlassOcarina") != null)
            throw new Exception("Expected the Viking at the fortress approach");
        Take("Scroll_Knowledge");
        using (new SeededEngine(28)) touch.Commit(touch.Option("Scroll_Knowledge", Command.Read));
        if (!hero.HasMovement(Movements.mkFly)) throw new Exception("Missing Levitation lesson");
        var stop = Take("Scroll_TimeStop");
        Take("Scroll_Blessing");
        var targets = app.Open(touch.Option("Scroll_Blessing", Command.AimItemScroll), false);
        touch.Commit(targets.Choices.Single(c => c.Command == Command.ApplyItemScroll && c.Target == stop.UID));
        if (stop.State != ItemState.is_Blessed) throw new Exception("Time Stop was not blessed");
        Take("Scroll_Recall");
        var wand = Take("Wand_Wishing");
        int before = app.Turn, charges = wand.Bonus;
        var wish = app.Open(touch.Option("Wand_Wishing", Command.EnterWish), false);
        if (!app.Perform(wish.Choices.Single(c => c.Command == Command.Wish), "glass ocarina") ||
            app.Turn != before + 1 || wand.Bonus != charges - 1 || hero.FindItem("GlassOcarina")?.Owner != hero)
            throw new Exception("Expected one charged wish for a Glass Ocarina");
        touch.Commit(touch.Option("Scroll_Recall", Command.Read));
        if (hero.CurrentField.LandID != GlobalVars.Land_Village) throw new Exception("Recall failed");
        touch.Commit(touch.Option("Scroll_TimeStop", Command.Read));
        if (!game.TimeStop || hero.GetAbility(AbilityID.Ab_MusicalAcuity) != 0 ||
            hero.FindItem("Scroll_Knowledge") != null || hero.FindItem("Scroll_Blessing") != null ||
            hero.FindItem("Scroll_Recall") != null || hero.FindItem("Scroll_TimeStop") != null)
            throw new Exception("Expected an untrained musician with Time Stop");
        Play(-1);
        var source = hero.CurrentField;
        if (source.LandID != GlobalVars.Land_Muspelheim || hero.GetAbility(AbilityID.Ab_MusicalAcuity) != 1)
            throw new Exception("First Ocarina trip failed");

        Item FindRelic() => Enumerable.Range(0, source.Items.Count).Select(i => source.Items[i]).Single(item =>
            item.Entry.Sign is "Amulet_Ethereality" or "Amulet_Might" or "BlazingCape" or "CrystalGloves" or
            "KnowledgeHelm" or "NorseBoots" or "WarVest");
        var relic = FindRelic();
        string sign = relic.Entry.Sign;
        int relicId = relic.CLSID;
        var site = relic.Location.Clone();
        Console.WriteLine($"Muspelheim arrival {app.Position} on turn {app.Turn}, {sign} at {site}");
        if (revisit) {
            var landing = hero.Location.Clone();
            Play(GlobalVars.Land_Village);
            int retreat = app.Turn;
            var training = hero.GetAbility(AbilityID.Ab_MusicalAcuity);
            string village = app.Position;
            app.Restore(app.Checkpoint());
            hero = game.Player;
            touch.At(GlobalVars.Land_Village, retreat, village);
            if (!game.TimeStop || hero.FindItem(sign) != null || hero.GetAbility(AbilityID.Ab_MusicalAcuity) != training || training < 1)
                throw new Exception("Unexpected treasure or lost Time Stop or training after retreat");

            // Pick the newly visited land from the trained instrument's menu.
            using (new SeededEngine(43)) Play(GlobalVars.Land_Muspelheim);
            source = hero.CurrentField;
            if (source.LandID != GlobalVars.Land_Muspelheim || hero.Location.Equals(landing))
                throw new Exception("Expected a different landing in Muspelheim");
            relic = FindRelic();
            if (relic.Owner != source || relic.Entry.Sign != sign || !site.Equals(relic.Location))
                throw new Exception("Treasure changed during retreat");
            Console.WriteLine($"Re-entered Muspelheim at {app.Position} on turn {app.Turn}");
        }
        while (!hero.Location.Equals(site)) {
            if (!game.TimeStop) throw new Exception("Time Stop expired en route to " + sign);
            Step(FieldPlay.Search(hero.Location, source.Width, source.Height, FieldPlay.Order,
                (x, y) => hero.CanMove(source, x, y) && source.FindCreature(x, y) == null,
                (x, y) => site.Equals(x, y) ? 0 : -1, out _));
        }
        Collect(relic);
        int collected = app.Turn;
        var duration = hero.Effects.FindEffectByID(EffectID.eid_TimeStop).Duration;
        app.Restore(app.Checkpoint());
        hero = game.Player;
        source = hero.CurrentField;
        if (!game.TimeStop || hero.Effects.FindEffectByID(EffectID.eid_TimeStop).Duration != duration ||
            app.Turn != collected || !hero.Location.Equals(site) || source.LandID != GlobalVars.Land_Muspelheim ||
            hero.FindItem(sign)?.Owner != hero || source.Items.FindByCLSID(relicId) != null)
            throw new Exception("Treasure or Time Stop changed on reload");
        Play(GlobalVars.Land_Village);
        app.Restore(app.Checkpoint());
        hero = game.Player;
        if (!app.Ready || hero.CurrentField.LandID != GlobalVars.Land_Village || app.Turn != collected + 1 ||
            hero.FindItem(sign)?.Owner != hero || hero.FindItem(sign).Count != 1 ||
            hero.FindItem("GlassOcarina")?.Count != 1 || hero.FindItem("Wand_Wishing")?.Bonus != charges - 1)
            throw new Exception("Return with Ocarina and treasure did not survive reload");
        if (fromVillage && hero.Money != 682) throw new Exception("Unexpected final purse");
        if (fromVillage && Environment.GetEnvironmentVariable("MIDGARD_MUSPELHEIM_RESULT") is string path) {
            var expected = File.ReadAllText(path);
            var actual = $"{sign} {app.Turn} {hero.Money}";
            if (expected != actual) throw new Exception($"Engine returned {expected}, touch returned {actual}");
            Console.WriteLine($"OK  Village trip matched the engine after reload: {actual}");
        }
        Console.WriteLine($"OK  Returned with {sign} on turn {app.Turn}");
    }
}
