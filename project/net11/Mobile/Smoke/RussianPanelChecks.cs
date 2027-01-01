using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Harness;
using NWR.Mobile;
using NWR.Tests.Integration;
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

        Panel Reply(Choice choice)
        {
            var reply = app.Open(choice, false);
            var journal = Show(Command.Journal);
            Contains(journal.Title, "Последние сообщения");
            if (!journal.Text.StartsWith(reply.Title + " · " + reply.Text, StringComparison.Ordinal))
                throw new Exception("Latest message did not match the reply to " + choice.Label);
            return reply;
        }

        Choice Topic(int uid, string topic)
        {
            var person = Show(Command.Talk).Choices.Single(c => c.Id == uid);
            var topics = app.Open(person, false);
            Contains(topics.Text, "Выберите тему");
            return topics.Choices.Single(c => c.Label == topic);
        }

        Panel Ask(int uid, string topic) => Reply(Topic(uid, topic));

        // A valid name can itself contain dialogue markup.
        var hero = GlobalVars.nwrGame.Player;
        hero.Name = "Яр@#self#";
        var guard = Show(Command.Talk).Choices.Single();
        var hello = Ask(guard.Id, "Знакомство");
        Contains(hello.Text, "Здравствуй, Яр@#self#!");
        Contains(hello.Choices.Last().Label, "Другие темы");
        Contains(Ask(guard.Id, "Судьба").Text, "Судьба норнами");
        Contains(Ask(guard.Id, "Деревня").Text, "Да помогут тебе асы");
        Contains(Ask(guard.Id, "Монстры").Text, "Монстры");

        var menu = Show(Command.Melee);
        Contains(menu.Title, "Удар");
        var target = menu.Choices.Single(c => c.Command == Command.ConfirmMelee && c.Id == guard.Id);
        var warning = app.Open(target, false);
        Contains(warning.Text, "один ход");
        var strike = warning.Choices.Single(c => c.Command == Command.Attack);
        Contains(strike.Label, "Удар");
        app.Open(new("", Command.Inspect, 6, 4), false);
        if (app.Perform(strike)) throw new Exception("Cancelled attack on guard was accepted");

        var village = app.Checkpoint();
        hero.SetSkill(SkillID.Sk_Spellcasting, 10);
        hero.MPMax = hero.MPCur = 30;
        Choice Spell(EffectID id) => Show(Command.Spells).Choices.Single(x => x.Id == (int)id);
        string GuardTarget(string prompt)
        {
            var targets = app.Open(Spell(EffectID.eid_DrawLife), false);
            Contains(targets.Text, prompt);
            return targets.Choices.Single(c => c.Target == guard.Id).Label;
        }
        string russian = GuardTarget("Выберите существо");
        Contains(russian, "стражник");
        string title = app.Open(Spell(EffectID.eid_Entomb), false).Title;
        if (!app.TrySetLanguage(GameLanguage.English)) throw new Exception("English spellbook unavailable");
        var english = app.Open(Spell(EffectID.eid_Entomb), false);
        Contains(english.Text, "Choose a direction");
        Contains(english.Choices.Single(c => c.Target == 2).Label, "Northeast");
        Contains(GuardTarget("Choose a creature"), "guardsman");
        if (english.Title == title || !app.TrySetLanguage(GameLanguage.Russian) ||
            GuardTarget("Выберите существо") != russian || hero.MPCur != 30)
            throw new Exception("Changed target, stale spell title or mana spent switching languages");
        var spell = Spell(EffectID.eid_Entomb);
        Contains(spell.Label, "ОМ");
        var aim = app.Open(spell, false).Choices.Single(x => x.Target == 2);
        Contains(aim.Label, "Северо-восток");
        if (app.Turn != 0 || !app.Perform(aim) || hero.MPCur != 17 || app.Turn != 1)
            throw new Exception("Expected only the confirmed Entomb cast to spend a turn and 13 MP");
        // Restore the village before Entomb and reveal the adjacent squares.
        app.Restore(village);
        app.Act(4);
        int before = app.Turn;
        foreach (var id in new[] { GlobalVars.cid_Jarl, GlobalVars.cid_Merchant, GlobalVars.cid_Oldman }) {
            var npc = TestWorld.PlaceCreatureNearPlayer(GlobalVars.nwrGame, id);
            var greeting = Ask(npc.UID, "Знакомство");
            Contains(greeting.Text, id == GlobalVars.cid_Merchant ? "Приветствую тебя, мой друг!" : $"Я зовусь {npc.Name},");
            var news = Ask(npc.UID, "Деревня");
            Contains(news.Text, "Рагнарок");
            if (news.Text.Contains('@')) throw new Exception("Topic markup visible in village news");
            var fate = Ask(npc.UID, "Рагнарок");
            if (id == GlobalVars.cid_Merchant) {
                Contains(fate.Text, "древа Иггдразиль!");
                continue;
            }
            Contains(fate.Text, "Битву Битв");
            Contains(Ask(npc.UID, "Участь викинга").Text, "в центр Мидгарда");
            if (id != GlobalVars.cid_Oldman) continue;
            var offer = Ask(npc.UID, "Задание");
            Contains(offer.Text, "Прогони или одолей");
            if (offer.Choices.Any(c => c.Label == "В этом лесу больше нет врагов!") != npc.FieldCleared)
                throw new Exception("Russian reward choice disagrees with forest clearance");
            // Reading the journal closes the conversation. Reopen the offer for a live reply.
            var quest = Topic(npc.UID, "Задание");
            var accept = app.Open(quest, false).Choices.Single(c => c.Label == "Я прогоню или одолею их всех!");
            Contains(Reply(accept).Text, "Иди-иди");
        }
        if (app.Turn != before) throw new Exception("Conversations spent a turn");
        Console.WriteLine("OK  Russian character, inspection, melee, spell targeting, four village dialogues and recent messages");
    }
}
