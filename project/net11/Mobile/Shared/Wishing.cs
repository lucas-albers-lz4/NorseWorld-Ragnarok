using NWR.Game;
using NWR.Game.Types;
using NWR.Harness;
using NWR.Items;

namespace NWR.Mobile;

public sealed partial class Midgard
{
    sealed record WishPrompt(Item Wand, int Charges, int Turn)
        : Choice(L("Make a wish", "Загадать желание"), Command.EnterWish, Wand.UID);
    sealed record WishAnswer(WishPrompt Prompt) : Choice(L("Wish", "Загадать"), Command.Wish, Prompt.Id);
    WishAnswer? pendingWish;

    WishPrompt? WishOption(Item wand)
    {
        var p = game.Player;
        if (!Ready || ChoosingLanding || p.RestrictedForm || p.InWater || p.Blindness ||
            wand.Entry.Sign != "Wand_Wishing" || !wand.Identified || wand.Owner != p ||
            wand.Bonus <= 0 || !Items(false).Contains(wand)) return null;
        return new(wand, wand.Bonus, Turn);
    }

    Panel EnterWish(Choice choice)
    {
        if (choice is not WishPrompt prompt || prompt != WishOption(prompt.Wand))
            return new(L("Inventory", "Вещи"), L("You cannot use this wand now.", "Сейчас нельзя использовать эту палочку."));
        pendingWish = new WishAnswer(prompt);
        return new(L("Make a wish", "Загадать желание"),
            L("Enter an item name. Wishing takes one turn and one charge, even if the wish fails.",
                "Введите название предмета. Вы потратите один ход и один заряд, даже если желание не исполнится."), pendingWish);
    }

    bool MakeWish(Choice choice, string input)
    {
        if (choice is not WishAnswer answer || !ReferenceEquals(answer, pendingWish) ||
            answer.Prompt != WishOption(answer.Prompt.Wand) || string.IsNullOrWhiteSpace(input)) return false;
        pendingWish = null;

        // Let the game parse quantity, substitutions and unique-item rules.
        var host = (HeadlessHost)GlobalVars.nwrHost;
        var previous = host.InputRequested;
        IInputAcceptProc? accept = null;
        host.InputRequested = (_, callback) => accept = callback;
        try { game.DoPlayerAction(CreatureAction.caItemUse, answer.Id); }
        finally { host.InputRequested = previous; }
        if (game.TurnState != TurnState.Done) return false;
        accept?.Invoke(input);
        game.ProcessGameStep(delayForcedTurn: false);
        return true;
    }
}
