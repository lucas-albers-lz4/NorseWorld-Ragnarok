using NWR.Game.Types;

namespace NWR.Mobile;

public sealed partial class Midgard
{
    // Done includes the final step after waking. Leave any outstanding
    // Locus Mastery decision to the same picker as a normal turn.
    public bool ForcedTurnPending => !Dead && !ChoosingLanding && game.TurnState != TurnState.Wait;

    // The client owns the last complete checkpoint. A disposed screen
    // must not step its old world or commit a partially resolved action.
    public async Task<bool> ResolveForcedTurnsAsync(Action progress, Func<bool> cancelled)
    {
        int steps = 0;
        while (!cancelled() && ForcedTurnPending) {
            progress();
            // Let the opening steps be seen. Speed up long involuntary
            // journeys while still yielding to the client between turns.
            await Task.Delay(steps++ < 3 ? 100 : 20);
            if (cancelled()) return false;
            AdvanceForcedTurn();
        }
        return !cancelled();
    }

    public void AdvanceForcedTurn()
    {
        if (!ForcedTurnPending) return;
        // Restoring an Insanity snapshot may also restore the same turn number.
        var before = (Turn, game.TurnState, game.Player.Prowling);
        game.ProcessGameStep(delayForcedTurn: false);
        if (ForcedTurnPending && (Turn, game.TurnState, game.Player.Prowling) == before)
            throw new InvalidOperationException("A forced turn failed to advance.");
    }
}
