using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Mobile;
using NWR.Tests.Integration;
using ZRLib.Map;

internal static class UndeadChecks
{
    public static void Run(string root)
    {
        using var app = new Midgard(root);
        var game = GlobalVars.nwrGame;
        var hero = game.Player;
        hero.SetSkill(SkillID.Sk_Spellcasting, 10);
        hero.MPCur = hero.MPMax = 30;
        var orb = TestWorld.SpawnItem(hero, "ImprisoningOrb", 1, true);
        orb.State = ItemState.is_Normal;
        var field = hero.CurrentField;
        var guard = (NWCreature)field.FindCreature(34, 11);
        guard.TransferTo(hero.LayerID, field.Coords.X, field.Coords.Y, 35, 11, StaticData.MapArea, true, false);
        var vampire = field.AddCreature(34, 11, game.FindDataEntry("Vampire").GUID);
        var tile = field.GetTile(34, 11);
        Panel Orb() => app.Open(new("", Command.AimOrb, orb.UID), false);
        Panel Spell() => app.Open(new("", Command.Aim, (int)EffectID.eid_DrawLife), false);
        bool Matches(Choice c) => c.Target == vampire.UID;
        if (vampire.State != CreatureState.Undead) throw new Exception("Expected undead target");
        var spell = Spell().Choices.Single(Matches);
        var use = Orb().Choices.Single(Matches);
        tile.ExcludeState(BaseTile.TS_SEEN);
        if (Spell().Choices.Any(Matches) || Orb().Choices.Any(Matches) ||
            app.Perform(use) || app.Perform(spell) || app.Turn != 0 || hero.MPCur != 30)
            throw new Exception("Unseen undead target");
        tile.IncludeState(BaseTile.TS_SEEN);
        bool fired = app.Perform(Orb().Choices.Single(Matches));
        if (!fired || app.Turn != 1 ||
            vampire.LayerID != GlobalVars.Layer_Vanaheim || app.Perform(spell))
            throw new Exception($"turn {app.Turn} state {vampire.State} layer {vampire.LayerID} expected {GlobalVars.Layer_Vanaheim}, {app.Message}");
        Console.WriteLine("OK  Visible undead targets, hidden rejection and orb banishment");
    }
}
