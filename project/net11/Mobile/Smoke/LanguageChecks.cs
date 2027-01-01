using NWR.Game;
using NWR.Game.Types;
using NWR.Harness;
using NWR.Mobile;
using NWR.Tests.Integration;
using ZRLib.Core;

internal static class LanguageChecks
{
    public static void Run(string root)
    {
        const string name = "Ярослав";
        byte[] save;
        using (var russian = new Midgard(root, language: GameLanguage.Russian)) {
            CheckLocale("ru", "Наполнить флакон");
            russian.CreateHero((int)SysCreature.sc_First, name);
            CheckLocale("ru", "Наполнить флакон");
            if (russian.HeroName != name) throw new Exception("Cyrillic hero name changed");
            var world = GlobalVars.nwrGame;
            var hero = world.Player;
            var host = (HeadlessHost)GlobalVars.nwrHost;
            var position = (hero.PosX, hero.PosY);
            var messages = host.Messages.ToArray();
            foreach (var lang in new[] { GameLanguage.English, GameLanguage.Russian }) {
                if (!russian.TrySetLanguage(lang) || russian.Language != lang ||
                    world != GlobalVars.nwrGame || world.Player != hero || russian.Turn != 0 ||
                    (hero.PosX, hero.PosY) != position || !messages.SequenceEqual(host.Messages))
                    throw new Exception("Changing language altered the world or message history");
                if (lang == GameLanguage.English) CheckLocale("en", "FillVial");
                else CheckLocale("ru", "Наполнить флакон");
            }
            save = russian.Checkpoint();
        }
        using (var english = new Midgard(root, save)) {
            CheckLocale("en", "FillVial");
            if (english.HeroName != name || english.Turn != 0) throw new Exception("English restore changed the hero");
            save = english.Checkpoint();
        }
        using (var restored = new Midgard(root, save, GameLanguage.Russian)) {
            CheckLocale("ru", "Наполнить флакон");
            if (restored.HeroName != name || restored.Turn != 0) throw new Exception("Russian restore changed the hero");
        }
        ShopChecks.CheckLanguages(root);
        CheckDialogs(root);
        Console.WriteLine("OK  Russian startup, Cyrillic hero creation and English/Russian checkpoint exchange");
    }

    static void CheckDialogs(string root)
    {
        using var app = new Midgard(root);
        var game = GlobalVars.nwrGame;
        app.Act(4);
        var smith = TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_Eitri);
        var anvil = TestWorld.SpawnItem(game.Player, "PlatinumAnvil", 1, true);
        var captives = new[] { GlobalVars.cid_Agnar, GlobalVars.cid_Haddingr, GlobalVars.cid_Ketill }
            .Select(id => TestWorld.PlaceCreatureNearPlayer(game, id)).ToArray();
        int turn = app.Turn;
        Panel Open(Choice choice) => app.Open(choice, false);
        Panel Ask(int id, int title)
        {
            var npc = Open(new("", Command.Talk)).Choices.Single(c => c.Id == id);
            var topic = Open(npc).Choices.Single();
            if (topic.Label != BaseLocale.GetStr(title)) throw new Exception("Stale topic " + topic.Label);
            return Open(topic);
        }
        Choice Offer() => Ask(smith.UID, RS.rs_EitriTopic).Choices.Single(c => c.Label == BaseLocale.GetStr(RS.rs_Eitri_Yes));
        var expired = Offer();
        if (!app.TrySetLanguage(GameLanguage.Russian)) throw new Exception("Could not switch during Eitri trade");
        Open(expired);
        if (anvil.Owner != game.Player || smith.FindItem("DwarvenArm") == null)
            throw new Exception("Changing language kept Eitri's old offer active");
        foreach (var lang in new[] { GameLanguage.Russian, GameLanguage.English }) {
            if (!app.TrySetLanguage(lang)) throw new Exception("Language switch failed");
            foreach (var captive in captives) {
                var plea = Ask(captive.UID, RS.rs_Sacrifice);
                if (!plea.Text.Contains(BaseLocale.GetStr(RS.rs_VictimPleads)) ||
                    !plea.Choices.Any(c => c.Label == BaseLocale.GetStr(RS.rs_SetHimFree)))
                    throw new Exception("Stale prisoner dialogue for " + captive.Name);
            }
            Offer();
        }
        if (!app.TrySetLanguage(GameLanguage.Russian)) throw new Exception("Could not switch back");
        var answer = Open(Offer());
        if (!answer.Text.Contains(BaseLocale.GetStr(RS.rs_Eitri3)) || anvil.Owner != smith ||
            game.Player.FindItem("DwarvenArm") == null || app.Turn != turn)
            throw new Exception("Translated Eitri exchange failed");
        Console.WriteLine("OK  Live Eitri and captive conversations, stale offer cancellation and Russian exchange");
    }

    static void CheckLocale(string code, string label)
    {
        if (GlobalVars.nwrHost.LangExt != code || BaseLocale.GetStr(RS.rs_FillVial) != label)
            throw new Exception("Host and resource languages disagree for " + code);
    }
}
