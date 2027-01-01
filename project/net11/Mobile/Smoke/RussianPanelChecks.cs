using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Harness;
using NWR.Mobile;
using NWR.Tests.Integration.Scenarios;

internal static class RussianPanelChecks
{
    public static void Run(string root)
    {
        using var seed = new SeededEngine(58);
        using var app = new Midgard(root, language: GameLanguage.Russian);
        Panel Show(Command command) => app.Open(new("", command), false);
        static void Contains(string value, string text)
        {
            if (!value.Contains(text)) throw new Exception($"Expected '{text}' in '{value}'");
        }

        var character = Show(Command.Character);
        Contains(character.Text, "Сложение");
        Contains(character.Text, "Класс брони");
        Contains(Show(Command.Spells).Text, "Чародейство");
        var here = Show(Command.InspectMap).Choices.Single(x => x.Id == 5 && x.Target == 4);
        Contains(here.Label, "Ваша клетка");
        Contains(app.Open(here, false).Title, "Местность");

        var guard = Show(Command.Talk).Choices.Single();
        var topics = app.Open(guard, false);
        Contains(topics.Text, "Выберите тему");
        var hello = app.Open(topics.Choices.First(), false);
        Contains(hello.Text, app.HeroName);
        Contains(hello.Choices.Last().Label, "Другие темы");

        var menu = Show(Command.Melee);
        Contains(menu.Title, "Удар");
        var target = menu.Choices.Single(c => c.Command == Command.ConfirmMelee && c.Id == guard.Id);
        var warning = app.Open(target, false);
        Contains(warning.Text, "один ход");
        var strike = warning.Choices.Single(c => c.Command == Command.Attack);
        Contains(strike.Label, "Удар");
        app.Open(new("", Command.Inspect, 6, 4), false);
        if (app.Perform(strike)) throw new Exception("Cancelled attack on guard was accepted");

        var hero = GlobalVars.nwrGame.Player;
        hero.SetSkill(SkillID.Sk_Spellcasting, 10);
        hero.MPMax = hero.MPCur = 30;
        var spell = Show(Command.Spells).Choices.Single(x => x.Id == (int)EffectID.eid_Entomb);
        Contains(spell.Label, "ОМ");
        var aim = app.Open(spell, false).Choices.Single(x => x.Target == 2);
        Contains(aim.Label, "Северо-восток");
        if (app.Turn != 0 || !app.Perform(aim) || hero.MPCur != 17 || app.Turn != 1)
            throw new Exception("Expected only the confirmed Entomb cast to spend a turn and 13 MP");
        Console.WriteLine("OK  Russian character, inspection, guard dialogue, melee and spell targeting");
    }
}
