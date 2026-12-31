using NWR.Game;
using NWR.Game.Story;
using NWR.Game.Types;
using NWR.Harness;
using ZRLib.Core;

namespace NWR.Mobile;

public sealed partial class Midgard
{
    string? outcome;

    // The engine reports the result once. Keep the desktop score text in a
    // regular journal entry, without inferring a winner from later casualties.
    static string Victory => "Victory · " + BaseLocale.GetStr(RS.rs_RagnarokVictory);
    static string Defeat => "Defeat · " + BaseLocale.GetStr(RS.rs_RagnarokDefeat);

    void RecordOutcome(EventID result)
    {
        bool won = result == EventID.event_Victory;
        outcome = won ? Victory : Defeat;
        game.Journal.StoreMessage(won ? JournalItem.SIT_QUEST_Y : JournalItem.SIT_QUEST_N, outcome);
        ((HeadlessHost)GlobalVars.nwrHost).Messages.Add(outcome);
    }

    void RestoreOutcome()
    {
        outcome = null;
        if (!game.IsRagnarok || !game.RagnarokOutcomeReported) return;
        for (int i = game.Journal.Count - 1; i >= 0; i--) {
            var entry = game.Journal.GetItem(i);
            if ((entry.Type == JournalItem.SIT_QUEST_Y && entry.Text == Victory) ||
                (entry.Type == JournalItem.SIT_QUEST_N && entry.Text == Defeat)) {
                outcome = entry.Text;
                ((HeadlessHost)GlobalVars.nwrHost).Messages.Add(outcome);
                return;
            }
        }
    }
}
