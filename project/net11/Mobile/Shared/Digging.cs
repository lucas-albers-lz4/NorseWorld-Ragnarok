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
    sealed record DigChoice(Item Tool, NWField Field, int X, int Y, int Turn, int Direction, string Text)
        : Choice(Text, Direction == Directions.DtNone ? Command.AimPick : Command.Dig, Tool.UID, Direction);

    DigChoice DigOption(Item tool, int direction, string label)
    {
        var p = game.Player;
        return new(tool, p.CurrentField, p.PosX, p.PosY, Turn, direction, label);
    }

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
        if (item.CLSID == GlobalVars.iid_PickAxe)
            options.Add(DigOption(item, Directions.DtNone, L("Swing pickaxe", "Ударить киркой")));
        options.Add(DigOption(item, Directions.DtZenith, L("Dig up", "Копать вверх")));
        options.Add(DigOption(item, Directions.DtNadir, L("Dig down", "Копать вниз")));
    }

    bool CurrentDigChoice(DigChoice dig)
    {
        var p = game.Player;
        return dig.Turn == Turn && dig.Field == p.CurrentField && dig.X == p.PosX && dig.Y == p.PosY &&
            dig.Tool.UID == dig.Id && dig.Direction == dig.Target && Items(false).Contains(dig.Tool) && CanDig(dig.Tool);
    }

    Panel AimPick(Choice choice)
    {
        if (choice is not DigChoice aim || aim.Direction != Directions.DtNone ||
            !CurrentDigChoice(aim) || aim.Tool.CLSID != GlobalVars.iid_PickAxe)
            return new(L("Inventory", "Вещи"), L("You cannot swing this tool now.", "Сейчас нельзя ударить этим инструментом."));

        var options = new List<Choice>();
        for (int i = 0; i < Moves.Length; i++)
            if (i != 4) options.Add(DigOption(aim.Tool, Moves[i], DirectionLabels[i] + "  " + DirectionNames[i]));
        return new(ItemName(aim.Tool), L("Choose a direction for one swing.", "Выберите направление для одного удара."), options.ToArray());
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
        if (down > 0) options.Add(DigOption(picks[0], Directions.DtNadir, L("Continue digging down", "Продолжить копать вниз")));
        if (up > 0) options.Add(DigOption(picks[0], Directions.DtZenith, L("Continue digging up", "Продолжить копать вверх")));
    }

    bool Dig(Choice choice)
    {
        var p = game.Player;
        if (choice is not DigChoice dig || !CurrentDigChoice(dig)) return false;
        bool vertical = dig.Direction is Directions.DtZenith or Directions.DtNadir;
        if (!vertical && (dig.Tool.CLSID != GlobalVars.iid_PickAxe ||
            dig.Direction is < Directions.DtFlatFirst or > Directions.DtFlatLast)) return false;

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
        if (!vertical || Dead || p.CurrentField != dig.Field || p.PosX != dig.X || p.PosY != dig.Y) return true;
        bool up = dig.Direction == Directions.DtZenith;
        int left = game.DiggingTurnsLeftHere(up);
        if (left > 0) {
            MovementFeedback = left == 1 ? L("One swing left", "Остался один удар") :
                L($"{left} swings left", $"Осталось ударов: {left}");
        } else if (dig.Field.GetTile(dig.X, dig.Y).ForeBase == (up ? PlaceID.pid_HoleUp : PlaceID.pid_HoleDown)) {
            MovementFeedback = up ? L("Passage opened above", "Сверху открылся проход") : L("Passage opened below", "Снизу открылся проход");
        }
        return true;
    }
}
