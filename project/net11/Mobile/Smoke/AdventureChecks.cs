using NWR.Mobile;
using NWR.Game;
using NWR.Game.Types;
using NWR.Effects;
using NWR.Tests.Integration;

internal static class AdventureChecks
{
    public static void Run(string root, bool all)
    {
        using var app = new Midgard(root);
        Panel Open(Command command) => app.Open(new("", command), false);
        Panel Select(Choice choice) => app.Open(choice, false);
        var topics = Select(Open(Command.Talk).Choices.Single());
        var hello = Select(topics.Choices.Single(c => c.Label == "Greetings"));
        if (!hello.Text.Contains(app.HeroName) || app.Turn != 0)
            throw new Exception("Guard conversation");
        var p = GlobalVars.nwrGame.Player;
        if (!DialogScript.Check(p, p, "player.hasItem('Mace')")) throw new Exception("Script binding");
        if (Open(Command.Spells).Choices.Length != 0) throw new Exception("Viking spellbook");
        p.SetSkill(SkillID.Sk_Spellcasting, 10);
        p.MPCur = p.MPMax = 30;
        app.Act(4); // Reveal adjacent tiles before staging the conversation.
        int before = app.Turn;
        var elder = TestWorld.PlaceCreatureNearPlayer(GlobalVars.nwrGame, GlobalVars.cid_Oldman);
        var neighbors = Open(Command.Talk);
        var elderTopics = Select(neighbors.Choices.Single(c => c.Id == elder.UID));
        var offer = Select(elderTopics.Choices.Single(c => c.Label == "A task"));
        if (!offer.Text.Contains("Drive out or defeat every hostile creature") ||
            !offer.Choices.Any(c => c.Label == "I will drive them out or defeat them."))
            throw new Exception("Missing quest dialogue");
        if (offer.Choices.Any(c => c.Label == "No enemies remain in the forest.") != elder.FieldCleared)
            throw new Exception("Oldman reward choice disagrees with forest clearance");
        var fixture = Environment.GetEnvironmentVariable("MIDGARD_TEST_FIXTURE");
        if (!string.IsNullOrEmpty(fixture)) {
            // Only the east neighbor is visible immediately on fixture reload.
            var field = p.CurrentField;
            var guard = (NWR.Creatures.NWCreature)field.FindCreature(34, 11);
            guard.TransferTo(p.LayerID, field.Coords.X, field.Coords.Y, 35, 11, StaticData.MapArea, true, false);
            elder.TransferTo(p.LayerID, field.Coords.X, field.Coords.Y, 34, 11, StaticData.MapArea, true, false);
            File.WriteAllBytes(fixture, app.Checkpoint());
        }
        var book = Open(Command.Spells);
        var aim = Select(book.Choices.Single(c => c.Id == (int)EffectID.eid_Entomb));
        if (aim.Choices.Length != 8 || p.MPCur != 30 || app.Turn != before) throw new Exception("Target preview");
        if (app.Perform(aim.Choices[0] with { Target = 4 }) || p.MPCur != 30 || app.Turn != before)
            throw new Exception("Invalid direction");
        var drain = Select(book.Choices.Single(c => c.Id == (int)EffectID.eid_DrawLife));
        if (drain.Choices.Length == 0 || app.Perform(drain.Choices[0] with { Target = -123 }) || p.MPCur != 30)
            throw new Exception("Creature targeting");
        if (!app.Perform(aim.Choices[0]) || p.MPCur != 17 || app.Turn != before + 1)
            throw new Exception("Targeted cast");
        Console.WriteLine("OK  Guard, dialogue scripts, spell availability and target validation");
        var heroes = Open(Command.Heroes).Choices;
        if (heroes.Length != 6) throw new Exception("Missing hero");
        foreach (var hero in heroes.Where(h => all || h.Label == "Conjurer")) {
            app.CreateHero(hero.Id, "Astrid");
            p = GlobalVars.nwrGame.Player;
            if (!app.Ready || p.Entry.Sign != hero.Label || p.Name != "Astrid" || app.Turn != 0)
                throw new Exception("New " + hero.Label);
            if (hero.Label == "Conjurer") {
                var cast = Select(Open(Command.Spells).Choices.Single()).Choices.Single();
                if (!app.Perform(cast) || app.Turn != 1 || p.MPCur != 4) throw new Exception("First cast " + app.Health);
            }
            var position = app.Position;
            var gems = BazaarGems();
            app.Restore(app.Checkpoint());
            p = GlobalVars.nwrGame.Player;
            if (!gems.SequenceEqual(BazaarGems()))
                throw new Exception("Bazaar black gem stock changed on reload for " + hero.Label);
            if (p.Name != "Astrid" || p.Entry.Sign != hero.Label || app.Position != position)
                throw new Exception("Resume " + hero.Label);
            Console.WriteLine($"OK  Generated and reloaded {hero.Label}, {app.Health}, Bazaar black gems {gems.Length}");
            if (hero.Label == "Conjurer") CheckSpellbook(app);
        }
    }

    // Reuse each freshly generated world. A shop with no gems is valid.
    static (int X, int Y)[] BazaarGems()
    {
        var game = GlobalVars.nwrGame;
        var field = game.GetField(GlobalVars.Layer_Svartalfheim3, 2, 2);
        var shop = field.FindBuilding(54, 13);
        var merchant = (NWR.Creatures.NWCreature)shop.Holder;
        if (!merchant.IsTrader || merchant.State != CreatureState.Alive)
            throw new Exception("Missing Bazaar tool merchant");
        var gems = new List<(int, int)>();
        int stock = 0;
        for (int i = 0; i < field.Items.Count; i++) {
            var item = field.Items[i];
            if (!shop.Area.Contains(item.PosX, item.PosY)) continue;
            stock++;
            if (item.Entry.Sign != "BlackGem") continue;
            // Shop quotes use the building holder. Restored ground items
            // belong to the field. CanBuy would also change the message log.
            int price = item.GetTradePrice(game.Player, merchant);
            if (item.Count != 1 || price != 9600 || game.Player.Money >= price)
                throw new Exception($"Unexpected black gem count {item.Count}, price {price} or purse {game.Player.Money}");
            gems.Add((item.PosX, item.PosY));
        }
        if (stock != 75) throw new Exception($"Bazaar tool shop has {stock} items");
        return gems.Order().ToArray();
    }

    // #91. Exercise the shared browser/Android menu and its final cast guard.
    // SpellCommandTests checks the effects separately via the engine command.
    static void CheckSpellbook(Midgard app)
    {
        var p = GlobalVars.nwrGame.Player;
        p.MPMax = 13;
        app.Act(4); // Refresh visibility around the restored hero before placing a target.
        var elder = TestWorld.PlaceCreatureNearPlayer(GlobalVars.nwrGame, GlobalVars.cid_Oldman);
        Check(EffectID.eid_DrawLife, 9, 11, elder.UID);
        Check(EffectID.eid_Infravision, 4, 12);
        Check(EffectID.eid_Reflect, 5, 11);
        Check(EffectID.eid_Entomb, 7, 13, 1);
        Console.WriteLine("OK  Conjurer spellbook skill and mana limits, stale choices and cast costs");

        void Check(EffectID spell, int level, int cost, int? target = null)
        {
            int turn = app.Turn;
            IEnumerable<Choice> Offers() => app.Open(new("", Command.Spells), false).Choices
                .Where(c => c.Id == (int)spell);
            p.SetSkill(SkillID.Sk_Spellcasting, level);
            p.MPCur = cost;
            var aim = app.Open(Offers().Single(), false);
            var cast = aim.Choices.Single(c => target == null || c.Target == target);
            if (app.Turn != turn || p.MPCur != cost)
                throw new Exception($"{spell} spent resources while aiming");

            Reject(level - 1, cost);
            Reject(level, cost - 1);
            p.MPCur = cost;
            if (!app.Perform(cast) || app.Turn != turn + 1 || p.MPCur != 0)
                throw new Exception($"{spell} at threshold, {app.Health}");

            void Reject(int skill, int mp)
            {
                p.SetSkill(SkillID.Sk_Spellcasting, skill);
                p.MPCur = mp;
                if (Offers().Any() || app.Perform(cast) || app.Turn != turn || p.MPCur != mp)
                    throw new Exception($"{spell} ineligible at skill {skill}, MP {mp}");
            }
        }
    }
}
