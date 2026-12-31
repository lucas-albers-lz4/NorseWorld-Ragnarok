using NWR.Game.Types;

namespace NWR.Mobile;

public sealed partial class Midgard
{
    // Done includes the final step after waking. Leave any outstanding
    // Locus Mastery decision to the same picker as a normal turn.
    public bool ForcedTurnPending => !Dead && !ChoosingLanding && game.TurnState != TurnState.Wait;

    public void AdvanceForcedTurn()
    {
        if (!ForcedTurnPending) return;
        var before = (Turn, game.TurnState);
        game.ProcessGameStep(delayForcedTurn: false);
        if (ForcedTurnPending && (Turn, game.TurnState) == before)
            throw new InvalidOperationException("A forced turn failed to advance.");
    }
}
