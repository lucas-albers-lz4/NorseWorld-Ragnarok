using NWR.Game.Types;
using NWR.Items;
using NWR.Effects;

namespace NWR.Mobile;

public sealed partial class Midgard
{
    sealed record WandAim(Item Wand, int Charges, int Turn)
        : Choice("Aim wand", Command.AimDeath, Wand.UID);
    sealed record WandRay(WandAim Aim, int Index)
        : Choice(Labels[Index] + "  " + Actions[Index], Command.FireDeath, Aim.Id, Index);

    WandAim? pendingDeath;

    WandAim? DeathOption(Item wand)
    {
        var p = game.Player;
        if (!Ready || ChoosingLanding || p.RestrictedForm || p.InWater || p.Blindness ||
            wand.Entry.Sign != "Wand_Death" || !wand.Identified || wand.Owner != p ||
            wand.Bonus <= 0 || !Items(false).Contains(wand)) return null;
        return new(wand, wand.Bonus, Turn);
    }

    Panel AimDeath(Choice choice)
    {
        if (choice is not WandAim aim || aim != DeathOption(aim.Wand))
            return new("Inventory", "You cannot use this wand now.");
        pendingDeath = aim;
        return new(ItemName(aim.Wand), "Choose a direction. The ray can reflect back at you.",
            Enumerable.Range(0, Moves.Length).Where(i => i != 4).Select(i => new WandRay(aim, i)).ToArray());
    }

    bool FireDeath(Choice choice)
    {
        if (choice is not WandRay ray || !ReferenceEquals(ray.Aim, pendingDeath) ||
            ray.Aim != DeathOption(ray.Aim.Wand) || ray.Id != ray.Aim.Id || ray.Index != ray.Target) return false;
        pendingDeath = null;
        var ext = new EffectExt();
        ext.SetParam(EffectParams.ep_Direction, Moves[ray.Index]);
        game.DoPlayerAction(CreatureAction.caItemUse, ray.Id, ext);
        game.ProcessGameStep(delayForcedTurn: false);
        return true;
    }
}
