using System.Diagnostics;
using NWR.Effects;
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
            // Confused Time Stop can run for 10,000 turns. Group the display
            // updates, keeping each engine step and yielding after a short slice.
            bool burst = steps++ >= 3 && Hurtling();
            await Task.Delay(burst ? 1 : steps <= 3 ? 100 : 20);
            long start = Stopwatch.GetTimestamp();
            for (int tick = 0; tick < 64; tick++) {
                if (cancelled()) return false;
                AdvanceForcedTurn();
                if (!burst || !ForcedTurnPending || !Hurtling() ||
                    Stopwatch.GetElapsedTime(start).TotalMilliseconds >= 8) break;
            }
        }
        return !cancelled();
    }

    bool Hurtling() => game.Player.Effects.FindEffectByID(EffectID.eid_HurtleThroughTime) != null;

    public void AdvanceForcedTurn()
    {
        if (!ForcedTurnPending) return;
        // Restoring an Insanity snapshot may also restore the same turn number.
        var before = (Turn, game.TurnState, game.Player.Prowling);
        game.ProcessGameStep(delayForcedTurn: false);
        if (ForcedTurnPending && (Turn, game.TurnState, game.Player.Prowling) == before)
            throw new InvalidOperationException(L("A forced turn failed to advance.", "Не удалось завершить вынужденный ход."));
    }
}
