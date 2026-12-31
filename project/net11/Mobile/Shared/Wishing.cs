using NWR.Game;
using NWR.Game.Types;
using NWR.Harness;
using NWR.Items;

namespace NWR.Mobile;

public sealed partial class Midgard
{
    sealed record WishPrompt(Item Wand, int Charges, int Turn)
        : Choice("Make a wish", Command.EnterWish, Wand.UID);
    sealed record WishAnswer(WishPrompt Prompt) : Choice("Wish", Command.Wish, Prompt.Id);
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
            return new("Inventory", "You cannot use this wand now.");
        pendingWish = new WishAnswer(prompt);
        return new("Make a wish", "Enter an item name. Wishing takes one turn and one charge, even if the wish fails.", pendingWish);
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
