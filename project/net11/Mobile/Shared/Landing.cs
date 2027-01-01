using BSLib;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;

namespace NWR.Mobile;

public sealed partial class Midgard
{
    TargetObj? landing;
    public bool ChoosingLanding => landing != null && !Dead;

    void RequestLanding(EffectID effect, object source, InvokeMode mode, EffectExt ext)
    {
        if (effect != EffectID.eid_Relocation || !ext.IsRequire(EffectParams.ep_Place)) return;
        ClearLanding();
        landing = new TargetObj { EffID = effect, Source = source, InvMode = mode, Ext = ext };
    }

    void ClearLanding()
    {
        landing?.Dispose();
        landing = null;
    }

    Panel LandingOptions(Choice choice)
    {
        var p = game.Player;
        var field = p.CurrentField;
        string title = L("Locus Mastery", "Выбор места");
        string blocked = L("A blocked destination gives a random landing.",
            "Если клетка недоступна, место будет выбрано случайно.");
        string land = L("Land at", "Переместиться в клетку");
        // Offer coordinates without testing terrain, occupants or hidden traps.
        if (choice.Command == Command.Inspect && (uint)choice.Id < Columns && (uint)choice.Target < Rows) {
            int x = p.PosX + choice.Id - Columns / 2, y = p.PosY + choice.Target - Rows / 2;
            if (field.IsValid(x, y))
                return new(title, blocked,
                    new Choice($"{land} {x}, {y}", Command.Land, x, y));
        }
        if (choice.Command == Command.LandingRow && (uint)choice.Id < field.Height)
            return new(title, L("Choose a column. ", "Выберите столбец. ") + blocked,
                Enumerable.Range(0, field.Width).Select(x =>
                    new Choice($"{land} {x}, {choice.Id}", Command.Land, x, choice.Id)).ToArray());
        return new(title, L($"Choose a row or close and tap the map. You are at {Position}.",
                $"Выберите строку или закройте окно и коснитесь карты. Вы в клетке {Position}."),
            Enumerable.Range(0, field.Height).Select(y => new Choice(L($"Row {y}", $"Строка {y}"), Command.LandingRow, y)).ToArray());
    }

    bool Land(Choice choice)
    {
        if (choice.Command != Command.Land || !game.Player.CurrentField.IsValid(choice.Id, choice.Target)) return false;
        using var target = landing!;
        landing = null;
        MovementFeedback = "";
        target.Ext.SetParam(EffectParams.ep_Place, new ExtPoint(choice.Id, choice.Target));
        game.Player.UseEffect(target.EffID, target.Source, target.InvMode, target.Ext);
        return true;
    }
}
