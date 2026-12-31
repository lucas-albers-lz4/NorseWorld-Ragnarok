using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Mobile;
using ZRLib.Core;

internal static class CharacterChecks
{
    public static void Run(string root)
    {
        using var app = new Midgard(root);
        var hero = GlobalVars.nwrGame.Player;
        hero.SetAbility(AbilityID.Ab_Levitation, 1);
        hero.SetAbility(AbilityID.Ab_MusicalAcuity, 0);
        hero.SetSkill(SkillID.Sk_Spellcasting, 3);
        hero.SetSkill(SkillID.Sk_Alchemy, 0);
        hero.AddEffect(EffectID.eid_Phase, ItemState.is_Normal, EffectAction.ea_Persistent, 2, "");
        hero.AddEffect(EffectID.eid_TimeStop, ItemState.is_Normal, EffectAction.ea_Persistent, 4, "");

        var character = Midgard.Toolbar.Single(c => c.Command == Command.Character);
        string Inspect(int turn, bool phase, bool stop)
        {
            var panel = app.Open(character, false);
            var lines = panel.Text.Split('\n');
            if (!character.OpensPanel || app.Turn != turn || !app.Ready ||
                lines.Contains("Phase") != phase || lines.Contains("Time stop") != stop ||
                !lines.Contains("Levitation (1)") || !lines.Contains("Spellcasting (3)") ||
                panel.Text.Contains("Musical acuity") || panel.Text.Contains("Alchemy"))
                throw new Exception("Character mismatch on turn " + turn + "\n" + panel.Text);
            return panel.Text;
        }

        var initial = Inspect(0, true, true);
        app.Restore(app.Checkpoint());
        if (Inspect(0, true, true) != initial) throw new Exception("Character changed after reload");
        var touch = new TouchRoute(app);
        touch.Move(4, 2);
        Inspect(2, false, true);
        touch.Move(4, 2);
        Inspect(4, false, false);
        Console.WriteLine("OK  Character effects, abilities and skills across reload and expiry");
    }
}
