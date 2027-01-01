using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Universe;

namespace NWR.Mobile;

public sealed partial class Midgard
{
    sealed record Tune(Item Instrument, NWField Origin, int Turn, bool Trained)
        : Choice(L("Play ocarina", "Сыграть на окарине"), Command.AimOcarina, Instrument.UID);

    sealed record Destination(Tune Tune, string Name, int Land)
        : Choice(Name, Command.PlayOcarina, Tune.Id, Land);

    Tune? pendingOcarina;

    Tune? OcarinaOption(Item item)
    {
        var p = game.Player;
        if (!Ready || ChoosingLanding || p.RestrictedForm || p.Items.IndexOf(item) < 0 ||
            item.Owner != p || item.Count <= 0 || item.CLSID != GlobalVars.iid_GlassOcarina) return null;
        var ext = new EffectExt();
        Effect.InitParams(EffectID.eid_OcarinaUse, p, item, InvokeMode.im_Use, ref ext);
        return new(item, p.CurrentField, Turn, ext.IsRequire(EffectParams.ep_Land));
    }

    IEnumerable<Destination> Destinations(Tune tune)
    {
        if (!tune.Trained) {
            yield return new(tune, L("Play anyway", "Всё равно сыграть"), -1);
            yield break;
        }
        // Same grouped, sorted menu as the desktop SkillsWindow. The engine
        // picks the visited field and landing square only after confirmation.
        var lands = game.VisitedLands;
        for (int i = 0; i < lands.Count; i++)
            yield return new(tune, lands[i], (int)lands.GetObject(i));
    }

    Panel AimOcarina(Choice choice)
    {
        if (choice is not Tune tune || OcarinaOption(tune.Instrument) is not { } current || tune != current)
            return new(L("Inventory", "Вещи"), L("You cannot play this instrument now.", "Сейчас нельзя сыграть на этом инструменте."));
        pendingOcarina = current;
        return new(ItemName(current.Instrument), current.Trained
            ? L("Choose a land you have visited. Close to cancel.",
                "Выберите землю, в которой вы уже бывали. Чтобы отменить, закройте окно.")
            : L("Without Musical Acuity, you may travel without choosing where you land. Close to cancel.",
                "Без навыка «Музыкальный слух» окарина может перенести вас в случайное место. Чтобы отменить, закройте окно."),
            Destinations(current).ToArray());
    }

    bool PlayOcarina(Choice choice)
    {
        if (choice is not Destination dest || !ReferenceEquals(dest.Tune, pendingOcarina) ||
            dest.Tune != OcarinaOption(dest.Tune.Instrument) || !Destinations(dest.Tune).Contains(dest)) return false;
        pendingOcarina = null;
        var ext = new EffectExt();
        if (dest.Tune.Trained) ext.SetParam(EffectParams.ep_Land, dest.Land);
        game.DoPlayerAction(CreatureAction.caItemUse, dest.Id, ext);
        game.ProcessGameStep(delayForcedTurn: false);
        return true;
    }
}
