using NWR.Game;
using NWR.Game.Types;
using NWR.Harness;
using NWR.Mobile;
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
        Console.WriteLine("OK  Russian startup, Cyrillic hero creation and English/Russian checkpoint exchange");
    }

    static void CheckLocale(string code, string label)
    {
        if (GlobalVars.nwrHost.LangExt != code || BaseLocale.GetStr(RS.rs_FillVial) != label)
            throw new Exception("Host and resource languages disagree for " + code);
    }
}
