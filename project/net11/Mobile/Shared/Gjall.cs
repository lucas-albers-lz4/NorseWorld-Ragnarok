using NWR.Game;
using NWR.Game.Types;
using NWR.Items;

namespace NWR.Mobile;

public sealed partial class Midgard
{
    sealed record HornPrompt(Item Horn, int Turn)
        : Choice(L("Sound Gjall", "Протрубить в Гьялл"), Command.ConfirmGjall, Horn.UID);

    sealed record HornAction(HornPrompt Prompt)
        : Choice(L("Start Ragnarök", "Начать Рагнарок"), Command.SoundGjall, Prompt.Id);

    HornAction? pendingHorn;

    HornPrompt? HornOption(Item item)
    {
        var p = game.Player;
        if (!Ready || ChoosingLanding || p.RestrictedForm || game.IsRagnarok ||
            item.CLSID != GlobalVars.iid_Gjall || item.Owner != p || item.Count <= 0 ||
            p.Items.IndexOf(item) < 0) return null;
        return new(item, Turn);
    }

    Panel ConfirmGjall(Choice choice)
    {
        if (choice is not HornPrompt prompt || prompt != HornOption(prompt.Horn))
            return new(L("Inventory", "Вещи"), L("You cannot sound Gjall now.", "Сейчас нельзя протрубить в Гьялл."));
        pendingHorn = new(prompt);
        return new(L("Sound Gjall?", "Протрубить в Гьялл?"),
            L("This starts the final battle immediately and takes one turn. Close to cancel.",
                "Финальная битва начнётся сразу. Это займёт один ход. Чтобы отменить, закройте окно."), pendingHorn);
    }

    bool SoundGjall(Choice choice)
    {
        if (choice is not HornAction action || !ReferenceEquals(action, pendingHorn) ||
            action.Prompt != HornOption(action.Prompt.Horn)) return false;
        pendingHorn = null;
        game.DoPlayerAction(CreatureAction.caItemUse, action.Id);
        game.ProcessGameStep(delayForcedTurn: false);
        return true;
    }
}
