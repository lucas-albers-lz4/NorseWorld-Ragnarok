using NWR.Effects;
using NWR.Game;
using NWR.Game.Quests;
using NWR.Game.Types;
using NWR.Mobile;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

internal sealed partial class ThokkChecks
{
    void DeliverSpear()
    {
        using var route = new SeededEngine(58);
        using (new SeededEngine(43)) Play(GlobalVars.Land_GodsFortress);
        Walk(37, 5);
        Walk(47, 5);
        TakeOne("Potion_Phasing", 47, 14);

        // Reverse the escape route through the Bazaar's west wall.
        using (new SeededEngine(11)) Play(GlobalVars.Land_Bazaar);
        if (!hero.Location.Equals(3, 8)) throw new Exception("Missed Bazaar west wall");
        using (new SeededEngine(10)) Drink("Phasing");
        touch.Move(3, 18);
        if (hero.CurrentField != game.GetField(GlobalVars.Layer_Svartalfheim3, 1, 2) ||
            !hero.Location.Equals(61, 8) || hero.CurrentField.GetTile(61, 8).ForeBase != PlaceID.pid_Undefined ||
            hero.Effects.FindEffectByID(EffectID.eid_Phase) == null)
            throw new Exception("Did not clear the wall before Phasing expired");

        Resolve(GlobalVars.cid_Ketill, RS.rs_Ketill_DrownHim, last: false);
        Resolve(GlobalVars.cid_Agnar, RS.rs_Agnar_KickOutStump, last: false);
        Resolve(GlobalVars.cid_Haddingr, RS.rs_Haddingr_TwistSpear, last: true);
        var spear = Take("Gungnir", hero.PosX, hero.PosY);
        if (hero.Effects.FindEffectByID(EffectID.eid_Phase) != null ||
            hero.Effects.FindEffectByID(EffectID.eid_Invulnerable) != null)
            throw new Exception("Unexpected remaining protection at spear pickup");
        CheckSpear(delivered: false);
        Console.WriteLine($"Recovered Gungnir on turn {app.Turn}");

        using (new SeededEngine(47)) Play(GlobalVars.Land_Valhalla);
        var odin = game.FindCreature(GlobalVars.cid_Odin);
        Approach(odin, spear, allowOccupied: true, limit: 90);
        if (spear.Owner == hero) touch.Move(4);
        if (spear.Owner != odin) throw new Exception("Odin did not receive Gungnir");
        Console.WriteLine($"Odin accepted Gungnir on turn {app.Turn}");
        ReturnHome(deliveries: 5);
    }

    void Resolve(int id, int phrase, bool last)
    {
        var victim = game.FindCreature(id);
        Approach(victim, allowOccupied: true, limit: 150);
        int turn = app.Turn;
        Console.WriteLine($"Reached {victim.Entry.Sign} on turn {turn}");
        Panel Open(Choice choice) => app.Open(choice, false);
        Choice Reply(int text)
        {
            var talk = Open(new("", Command.Actions)).Choices.Single(c => c.Command == Command.Talk);
            var speaker = Open(talk).Choices.Single(c => c.Id == victim.UID);
            var topic = Open(speaker).Choices.Single(c => c.Label == BaseLocale.GetStr(RS.rs_Sacrifice));
            return Open(topic).Choices.Single(c => c.Command == Command.Topic && c.Label == BaseLocale.GetStr(text));
        }
        int Spears() => Enumerable.Range(0, hero.CurrentField.Items.Count).Select(i => hero.CurrentField.Items[i])
            .Where(item => item.CLSID == GlobalVars.iid_Gungnir).Sum(item => item.Count);
        Open(Reply(RS.rs_DoNothing));
        if (app.Turn != turn || victim.State != CreatureState.Alive || Spears() != 0)
            throw new Exception("Declining changed the sacrifice");
        var choice = Reply(phrase);
        Open(choice);
        Open(choice); // A repeated tap must not award a second spear.
        string journal = Open(new("", Command.Journal)).Text;
        if (journal.Contains(BaseLocale.GetStr(RS.rs_SacrificeAward)) != last ||
            game.GetVolatileState(id) != VolatileState.Destroyed)
            throw new Exception("Incorrect captive status or reward message");
        if (app.Turn != turn || victim.State != CreatureState.Dead || Spears() != (last ? 1 : 0) ||
            game.FindCreature(GlobalVars.cid_Vidur) != null) throw new Exception("Unexpected sacrifice result");
    }

    void CheckSpear(bool delivered)
    {
        foreach (int captive in new[] { GlobalVars.cid_Ketill, GlobalVars.cid_Agnar, GlobalVars.cid_Haddingr })
            if (game.GetVolatileState(captive) != VolatileState.Destroyed)
                throw new Exception("Lost captive resolution");
        var odin = game.FindCreature(GlobalVars.cid_Odin);
        int id = GlobalVars.iid_Gungnir;
        var stage = delivered ? QuestItemState.Completed : QuestItemState.Founded;
        var quest = Enumerable.Range(0, game.QuestsCount).Select(game.GetQuest).OfType<MainQuest>()
            .Single(q => q.ArtefactID == id);
        var owner = delivered ? odin : hero;
        var other = delivered ? hero : odin;
        var spear = Enumerable.Range(0, owner.Items.Count).Select(i => owner.Items[i]).Single(i => i.CLSID == id);
        if (odin.State != CreatureState.Alive || game.BifrostCollapsed || spear.Count != 1 || spear.Owner != owner ||
            other.FindItem("Gungnir") != null || quest.DeityID != GlobalVars.cid_Odin ||
            quest.IsComplete != delivered || quest.Stage != stage || game.CheckQuestItem(id, GlobalVars.cid_Odin) != stage)
            throw new Exception("Gungnir ownership or quest status changed");
    }
}
