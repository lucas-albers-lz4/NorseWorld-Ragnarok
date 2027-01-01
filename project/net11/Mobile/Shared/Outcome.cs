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
    static string Victory => L("Victory · ", "Победа · ") + BaseLocale.GetStr(RS.rs_RagnarokVictory);
    static string Defeat => L("Defeat · ", "Поражение · ") + BaseLocale.GetStr(RS.rs_RagnarokDefeat);

    void RecordOutcome(EventID result)
    {
        bool won = result == EventID.event_Victory;
        outcome = won ? Victory : Defeat;
        game.Journal.StoreMessage(won ? JournalItem.SIT_QUEST_Y : JournalItem.SIT_QUEST_N, outcome);
        ((HeadlessHost)GlobalVars.nwrHost).Messages.Add(outcome);
    }

    // Journal entries are saved verbatim. Recognize exact past translations
    // without treating arbitrary quest messages as an ending.
    static bool MatchesResult(string text, bool won) => won
        ? text == Victory || text is "Victory · Ragnarok done. The aesirs won."
            or "Победа · Рагнарок свершился. Боги победили."
        : text == Defeat || text is "Defeat · Ragnarok done. The aesirs overthrow."
            or "Поражение · Рагнарок свершился. Боги повержены.";

    // A language change must not replay the ending over later messages.
    void TranslateOutcome()
    {
        if (outcome == null) return;
        var messages = ((HeadlessHost)GlobalVars.nwrHost).Messages;
        int index = messages.LastIndexOf(outcome);
        outcome = MatchesResult(outcome, true) ? Victory : Defeat;
        if (index >= 0) messages[index] = outcome;
    }

    void RestoreOutcome()
    {
        outcome = null;
        if (!game.IsRagnarok || !game.RagnarokOutcomeReported) return;
        for (int i = game.Journal.Count - 1; i >= 0; i--) {
            var entry = game.Journal.GetItem(i);
            if ((entry.Type == JournalItem.SIT_QUEST_Y && MatchesResult(entry.Text, true)) ||
                (entry.Type == JournalItem.SIT_QUEST_N && MatchesResult(entry.Text, false))) {
                outcome = entry.Type == JournalItem.SIT_QUEST_Y ? Victory : Defeat;
                ((HeadlessHost)GlobalVars.nwrHost).Messages.Add(outcome);
                return;
            }
        }
    }
}
