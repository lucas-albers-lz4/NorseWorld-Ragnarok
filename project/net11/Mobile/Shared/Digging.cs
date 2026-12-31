using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Harness;
using NWR.Items;
using NWR.Universe;
using ZRLib.Core;

namespace NWR.Mobile;

public sealed partial class Midgard
{
    sealed record DigChoice(Item Tool, NWField Field, int X, int Y, int Turn, bool Up)
        : Choice(Up ? "Dig up" : "Dig down", Command.Dig, Tool.UID, Up ? Directions.DtZenith : Directions.DtNadir);

    bool CanDig(Item item)
    {
        var p = game.Player;
        if (!Ready || ChoosingLanding || p.RestrictedForm || item.Owner != p || item.Count <= 0) return false;
        return item.CLSID == GlobalVars.iid_PickAxe ||
            (item.Entry.Sign == "Wand_Tunneling" && item.Identified && !p.Blindness && item.Bonus > 0 && !p.InWater);
    }

    void AddDigChoices(Item item, List<Choice> options)
    {
        if (!CanDig(item)) return;
        var p = game.Player;
        options.Add(new DigChoice(item, p.CurrentField, p.PosX, p.PosY, Turn, true));
        options.Add(new DigChoice(item, p.CurrentField, p.PosX, p.PosY, Turn, false));
    }

    void AddResumeDigChoices(List<Choice> options)
    {
        var p = game.Player;
        if (!Ready || p.Prowling) return;
        int down = game.DiggingTurnsLeftHere(false), up = game.DiggingTurnsLeftHere(true);
        if (down == 0 && up == 0) return;

        // Leave the tool choice to Inventory when several picks are available.
        var picks = Items(false).Where(i => i.CLSID == GlobalVars.iid_PickAxe && CanDig(i)).Take(2).ToArray();
        if (picks.Length != 1) return;
        if (down > 0) options.Add(new DigChoice(picks[0], p.CurrentField, p.PosX, p.PosY, Turn, false)
            { Label = "Continue digging down" });
        if (up > 0) options.Add(new DigChoice(picks[0], p.CurrentField, p.PosX, p.PosY, Turn, true)
            { Label = "Continue digging up" });
    }

    bool Dig(Choice choice)
    {
        var p = game.Player;
        if (choice is not DigChoice dig || dig.Turn != Turn || dig.Field != p.CurrentField ||
            dig.X != p.PosX || dig.Y != p.PosY || dig.Tool.UID != choice.Id ||
            choice.Target != (dig.Up ? Directions.DtZenith : Directions.DtNadir) ||
            !Items(false).Contains(dig.Tool) || !CanDig(dig.Tool)) return false;

        // The engine validates a shaft only when its own tool prompt is answered.
        // Capture that request synchronously without consuming other targets.
        var host = (HeadlessHost)GlobalVars.nwrHost;
        using var target = new TargetObj();
        void Capture(EffectID effect, object source, InvokeMode mode, EffectExt ext)
        {
            if (source != dig.Tool || effect is not (EffectID.eid_PickAxeUse or EffectID.eid_Tunneling) ||
                !ext.IsRequire(EffectParams.ep_Direction)) return;
            target.EffID = effect;
            target.Source = source;
            target.InvMode = mode;
            target.Ext = ext;
        }
        var previous = host.TargetRequested;
        host.TargetRequested = previous + Capture;
        try { game.DoPlayerAction(CreatureAction.caItemUse, dig.Tool.UID); }
        finally { host.TargetRequested = previous; }
        if (target.Ext == null) return false;
        target.Ext.SetParam(EffectParams.ep_Direction, choice.Target);
        p.UseEffect(target.EffID, target.Source, target.InvMode, target.Ext);
        if (game.TurnState != TurnState.Done) return false;

        // One tap commits one swing. Pausing keeps the job in the checkpoint.
        game.ProcessGameStep(delayForcedTurn: false);
        if (game.IsDigging) game.PauseDigging();
        if (Dead || p.CurrentField != dig.Field || p.PosX != dig.X || p.PosY != dig.Y) return true;
        int left = game.DiggingTurnsLeftHere(dig.Up);
        if (left > 0) {
            MovementFeedback = left == 1 ? "One swing left" : $"{left} swings left";
        } else if (dig.Field.GetTile(dig.X, dig.Y).ForeBase == (dig.Up ? PlaceID.pid_HoleUp : PlaceID.pid_HoleDown)) {
            MovementFeedback = dig.Up ? "Passage opened above" : "Passage opened below";
        }
        return true;
    }
}
