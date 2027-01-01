using NWR.Game;
using NWR.Harness;

namespace NWR.Mobile;

public sealed partial class Midgard
{
    // The engine has a single active host. Static choice factories and instance
    // panels must both use the language of the current game.
    static string L(string english, string russian) =>
        GlobalVars.nwrHost.LangExt == "ru" ? russian : english;

    // A language preference is a UI change. Restoring a checkpoint here would
    // rebuild creature positions, touch traps and consume random numbers.
    public bool TrySetLanguage(GameLanguage language)
    {
        if (ChoosingLanding || ForcedTurnPending || !Enum.IsDefined(language)) return false;
        if (Language == language) return true;
        if (!((HeadlessHost)GlobalVars.nwrHost).TrySetLanguage(language)) return false;
        Language = language;
        speaker = null;
        replies.Clear();
        MovementFeedback = "";
        TranslateOutcome();
        return true;
    }

    static readonly Choice[] RussianToolbar = [
        new("Вещи", Command.Inventory), new("Действия", Command.Actions),
        new("Магия", Command.Spells), new("Герой", Command.Character), new("Меню", Command.Menu)
    ];

    public Choice[] ToolbarChoices => Language == GameLanguage.Russian ? RussianToolbar : Toolbar;
}
