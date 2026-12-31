using NWR.Creatures;
using NWR.Game.Types;
using NWR.Universe;
using ZRLib.Core;

namespace NWR.Mobile;

public sealed partial class Midgard
{
    sealed record MeleeTarget(NWCreature Creature, NWField Field, int Turn, int Direction, string Location)
        : Choice(Location, Command.ConfirmMelee, Creature.UID);

    sealed record Strike(MeleeTarget Aim)
        : Choice("Attack " + Aim.Creature.Name, Command.Attack, Aim.Id);

    Strike? pendingAttack;

    IEnumerable<MeleeTarget> MeleeTargets()
    {
        if (!Ready || ChoosingLanding) yield break;
        var p = game.Player;
        var field = p.CurrentField;
        foreach (var c in Visible(true, includeUndead: true)) {
            if (field.FindCreature(c.PosX, c.PosY) != c) continue;
            int dir = Directions.GetDirByCoords(p.PosX, p.PosY, c.PosX, c.PosY);
            yield return new(c, field, Turn, dir, LocationLabel(c));
        }
    }

    Panel Melee()
    {
        var options = MeleeTargets().ToArray();
        return new("Melee attack", options.Length == 0 ? "No visible adjacent creatures." :
            "Choose a creature next to you. You can cancel before attacking.", options);
    }

    Panel ConfirmMelee(Choice choice)
    {
        if (choice is not MeleeTarget aim || !MeleeTargets().Contains(aim))
            return new("Melee attack", "Choose a visible adjacent creature again.");
        pendingAttack = new(aim);
        return new("Attack " + aim.Creature.Name + "?", aim.Location +
            "\nAttacking costs one turn and can hurt allies. Close to cancel.", pendingAttack);
    }

    bool Attack(Choice choice)
    {
        // Desktop Ctrl+direction moves if the target has left. Revalidate
        // the actual occupant so confirmation cannot turn into a stray step.
        if (choice is not Strike strike || !ReferenceEquals(strike, pendingAttack) ||
            !MeleeTargets().Contains(strike.Aim)) return false;
        pendingAttack = null;
        game.DoPlayerAction(CreatureAction.caAttackMelee, strike.Aim.Direction);
        game.ProcessGameStep(delayForcedTurn: false);
        return true;
    }
}
