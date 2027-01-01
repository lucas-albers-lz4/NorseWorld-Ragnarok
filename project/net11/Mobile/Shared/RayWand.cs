using NWR.Game.Types;
using NWR.Items;
using NWR.Effects;

namespace NWR.Mobile;

public sealed partial class Midgard
{
    sealed record WandAim(Item Wand, int Charges, int Turn)
        : Choice(L("Aim wand", "Направить палочку"), Command.AimWand, Wand.UID);
    sealed record WandRay(WandAim Aim, int Index, string Label)
        : Choice(Label, Command.FireWand, Aim.Id, Index);

    Panel? pendingWand;

    // Android can report a dismissal after a different compass has opened.
    public void DismissWand(Panel? panel)
    {
        if (ReferenceEquals(panel, pendingWand)) pendingWand = null;
    }

    WandAim? RayWandOption(Item wand)
    {
        var p = game.Player;
        if (!Ready || ChoosingLanding || p.RestrictedForm || p.InWater || p.Blindness ||
            wand.Entry.Sign is not ("Wand_Death" or "Wand_Fire" or "Wand_Ice" or "Wand_Flaying" or "Wand_Stoning") ||
            !wand.Identified || wand.Owner != p ||
            wand.Bonus <= 0 || !Items(false).Contains(wand)) return null;
        return new(wand, wand.Bonus, Turn);
    }

    Panel AimWand(Choice choice)
    {
        if (choice is not WandAim aim || aim != RayWandOption(aim.Wand))
            return new(L("Inventory", "Вещи"), L("You cannot use this wand now.", "Сейчас нельзя использовать эту палочку."));
        return pendingWand = new(ItemName(aim.Wand), L("Choose a direction. The ray can reflect back at you.",
                "Выберите направление. Луч может отразиться и попасть в вас."),
            Enumerable.Range(0, Moves.Length).Where(i => i != 4)
                .Select(i => new WandRay(aim, i, DirectionLabels[i] + "  " + DirectionNames[i])).ToArray());
    }

    bool FireWand(Choice choice)
    {
        if (choice is not WandRay ray || pendingWand == null ||
            !pendingWand.Choices.Any(option => ReferenceEquals(option, ray)) ||
            ray.Aim != RayWandOption(ray.Aim.Wand) || ray.Id != ray.Aim.Id || ray.Index != ray.Target) return false;
        pendingWand = null;
        var ext = new EffectExt();
        ext.SetParam(EffectParams.ep_Direction, Moves[ray.Index]);
        game.DoPlayerAction(CreatureAction.caItemUse, ray.Id, ext);
        game.ProcessGameStep(delayForcedTurn: false);
        return true;
    }
}
