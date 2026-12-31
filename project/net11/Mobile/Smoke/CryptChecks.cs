using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Mobile;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

// Branch from the Blacksmith's earned Deep Caves checkpoint. Map and
// carrier positions guide the route, but all actions use touch controls.
internal static class CryptChecks
{
    public static void Run(string root, byte[] start)
    {
        using var load = new SeededEngine(97);
        using var app = new Midgard(root, start);
        using var branch = new SeededEngine(97);
        var touch = new TouchRoute(app);
        var game = GlobalVars.nwrGame;
        var hero = game.Player;
        var deep = game.GetField(GlobalVars.Layer_Svartalfheim2, 0, 0);
        var crypt = game.GetField(GlobalVars.Layer_Svartalfheim3, 0, 0);
        int helm = game.FindDataEntry("KnowledgeHelm").GUID;
        var relic = (Item)crypt.Items.FindByCLSID(helm);

        int Count(string sign) => Enumerable.Range(0, hero.Items.Count).Select(i => hero.Items[i])
            .Where(item => item.Entry.Sign == sign && item.Owner == hero).Sum(item => item.Count);

        if (!app.Ready || hero.CurrentField != deep || !hero.Location.Equals(26, 7) ||
            hero.Entry.Sign != "Blacksmith" || hero.Money != 255 || hero.FindItem("Ring_Invisibility")?.InUse != true ||
            Count("PlatinumAnvil") != 1 || Count("Potion_Phasing") != 2 || Count("KnowledgeHelm") != 0 ||
            relic?.Owner != crypt || relic.Count != 1 || crypt.LandID != GlobalVars.Land_Crypt)
            throw new Exception("Expected the Blacksmith's Deep Caves checkpoint and generated Knowledge Helm");
        Console.WriteLine($"Starting in the Deep Caves on turn {app.Turn}, helm at {relic.Location}");

        void Step(int dir) => touch.Move(dir == Directions.DtNone ? 4 :
            4 + Directions.Data[dir].DX + 3 * Directions.Data[dir].DY);

        void Walk(int fx, int fy, int x, int y)
        {
            var goal = hero.CurrentField.Layer.GetField(fx, fy).GetLayerTileCoords(x, y);
            int turn = app.Turn;
            while (!hero.CurrentField.GetLayerTileCoords(hero.Location).Equals(goal)) {
                if (app.Turn - turn >= 400) throw new Exception("Cave route stalled at " + app.Position);
                Step(FieldPlay.StepThroughCaves(hero, goal, returning: true));
            }
        }

        void Stairs() => touch.Commit(app.Open(new("", Command.Actions), false)
            .Choices.Single(c => c.Command == Command.Stairs));

        Walk(0, 0, 8, 4);
        Stairs();
        if (hero.CurrentField != crypt) throw new Exception("Missed the Crypt entrance");
        var exit = hero.Location;
        using var combat = new SeededEngine(97);
        touch.Commit(touch.Option("Potion_Phasing", Command.Use));
        if (Count("Potion_Phasing") != 1) throw new Exception("Unexpected Phasing supply");

        NWCreature? carrier = null;
        for (int i = 0; i < 80; i++) {
            if (hero.CurrentField != crypt) throw new Exception("Left the Crypt before collecting the helm");
            var npc = relic.Owner as NWCreature;
            var target = npc?.Location ?? relic.Location;
            if (npc != null && hero.IsNear(target)) {
                var actions = app.Open(new("", Command.Actions), false);
                var melee = app.Open(actions.Choices.Single(c => c.Command == Command.Melee), false);
                var aim = melee.Choices.SingleOrDefault(c => c.Id == npc.UID);
                // The carrier can move out of sight even at close range.
                if ((aim != null) != game.IsCreatureVisible(npc, crypt.GetTile(npc.PosX, npc.PosY)))
                    throw new Exception("Melee disagrees with the visible Crypt occupant");
                if (aim == null) touch.Move(4);
                else {
                    carrier = npc;
                    touch.Commit(app.Open(aim, false).Choices.Single(c => c.Command == Command.Attack));
                }
            } else {
                if (hero.Location.Equals(target)) break;
                Step(FieldPlay.Search(hero.Location, crypt.Width, crypt.Height, FieldPlay.Order,
                    (x, y) => hero.CanMove(crypt, x, y) &&
                        (crypt.FindCreature(x, y) == null || crypt.FindCreature(x, y) == npc),
                    (x, y) => x == target.X && y == target.Y ? 0 : -1, out _));
            }
        }
        if (carrier?.Entry.Sign != "Vampire" || carrier.State != CreatureState.Dead ||
            carrier.LastAttacker != hero || relic.Owner != crypt || !hero.Location.Equals(relic.Location))
            throw new Exception("Missing Vampire’s dropped Knowledge Helm");
        touch.Commit(touch.Ground().Choices.Single(c => c.Command == Command.PickUp && c.Id == relic.UID));
        if (relic.Owner != hero) throw new Exception("Did not recover the generated helm");
        int recovered = app.Turn;
        Console.WriteLine($"Recovered the Knowledge Helm on turn {recovered}");

        Walk(0, 0, exit.X, exit.Y);
        Stairs();
        if (hero.CurrentField != deep) throw new Exception("Missed Deep Caves return");
        Walk(0, 0, 26, 7);
        Stairs();
        if (hero.CurrentField.LandID != GlobalVars.Land_Caves) throw new Exception("Missed Caves return");
        using var home = new SeededEngine(94);
        Walk(1, 2, 61, 8);
        Stairs();
        if (hero.FindItem("KnowledgeHelm") != relic) throw new Exception("Lost the helm during the ascent");
        int returned = app.Turn;
        app.Restore(app.Checkpoint());
        hero = game.Player;
        if (!app.Ready || app.Turn != returned || hero.CurrentField != game.GetField(GlobalVars.Layer_Midgard, 4, 4) ||
            Count("KnowledgeHelm") != 1 || Count("PlatinumAnvil") != 1 || Count("Potion_Phasing") != 1 ||
            game.GetField(GlobalVars.Layer_Svartalfheim3, 0, 0).Items.FindByCLSID(helm) != null)
            throw new Exception("Crypt return or cargo lost on reload");
        if (Environment.GetEnvironmentVariable("MIDGARD_CRYPT_RESULT") is string path) {
            var expected = File.ReadAllText(path);
            var actual = $"{recovered} {app.Turn} {hero.Money} {hero.HPCur} {hero.Satiety}";
            if (actual != expected)
                throw new Exception($"Crypt pickup turn, return turn, gold, HP and satiety differ. Engine {expected}, touch {actual}");
        }
        Console.WriteLine($"OK  Back in Midgard on turn {returned} with the helm, anvil and last Phasing dose");
    }
}
