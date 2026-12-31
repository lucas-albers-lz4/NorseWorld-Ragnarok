using NWR.Game;
using NWR.Game.Types;
using ZRLib.Core;

namespace NWR.Mobile;

public sealed partial class Midgard
{
    Panel Character()
    {
        var p = game.Player;
        // Match SelfWindow: show effect names, never hidden durations or sources.
        var effects = new List<string>();
        for (int i = 0; i < p.Effects.Count; i++) effects.Add(p.Effects[i].Name);

        var abilities = new List<string>();
        for (var id = AbilityID.Ab_First; id <= AbilityID.Ab_Last; id++) {
            int value = p.GetAbility(id);
            if (value > 0) abilities.Add($"{BaseLocale.GetStr(StaticData.dbAbilities[(int)id].Name)} ({value})");
        }

        var skills = new List<string>();
        for (var id = SkillID.Sk_First; id <= SkillID.Sk_Last; id++) {
            int value = p.GetSkill(id);
            if (value > 0) skills.Add($"{BaseLocale.GetStr(StaticData.dbSkills[(int)id].Name)} ({value})");
        }

        static string Section(string title, List<string> entries) =>
            $"\n\n{title}\n" + (entries.Count == 0 ? "None" : string.Join("\n", entries));

        return new($"{p.Name} · {p.Entry.Name}", (outcome == null ? "" : outcome + "\n\n") +
            $"{Health}\nLevel {p.Level}   ·   Experience {p.Experience}\n\n" +
            $"Strength {p.Strength}\nDexterity {p.Dexterity}\nConstitution {p.Constitution}\n" +
            $"Armor class {p.ArmorClass}\nSpeed {p.Speed}\n\n{LoadLabel}" +
            Section("Active effects", effects) +
            Section(BaseLocale.GetStr(RS.rs_Abilities), abilities) +
            Section(BaseLocale.GetStr(RS.rs_Skills), skills));
    }
}
