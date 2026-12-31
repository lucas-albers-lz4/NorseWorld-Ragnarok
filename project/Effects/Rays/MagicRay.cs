using System;
using System.Collections.Generic;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using ZRLib.Core;

namespace NWR.Effects.Rays
{
    // Opt in only for magical attacks. Tools such as grappling hooks also use EffectRay.
    public abstract class MagicRay : EffectRay
    {
        private readonly List<(int X, int Y)> path = new();
        private NWCreature reflector;
        private NWCreature Attacker => reflector ?? Creature;

        protected override bool Trace(int x, int y, int x2, int y2, bool skipFirst, int magnitude)
        {
            path.Clear();
            path.Add((Creature.PosX, Creature.PosY));
            reflector = null;
            bool completed = AuxUtils.DoLine(x, y, x2, y2, Outbound, skipFirst);
            if (reflector == null) return completed;

            // The directed line includes its first tile plus magnitude further tiles.
            // Replay actual coordinates so even a shallow line retraces the same squares.
            int remaining = magnitude + 1 - (path.Count - 1);
            bool travel = true;
            for (int i = path.Count - 2; i >= 0 && remaining > 0 && travel; i--, remaining--) {
                var from = path[i + 1];
                var to = path[i];
                Dir = Directions.GetDirByCoords(from.X, from.Y, to.X, to.Y);
                LineProc(to.X, to.Y, ref travel);
            }
            return false;
        }

        private void Outbound(int x, int y, ref bool travel)
        {
            path.Add((x, y));
            LineProc(x, y, ref travel);
        }

        private static void Reward(NWCreature attacker, NWCreature victim)
        {
            if (attacker == victim) return;
            attacker.Experience += attacker.GetAttackExp(victim);
            if (attacker.IsPlayer) attacker.KnowIt(victim.CLSID);
        }

        // Death and encasing in ice bypass ApplyDamage. Only direct Death
        // already awards player XP. Any lethal return belongs to its reflector.
        protected void Kill(NWCreature victim, string message)
        {
            victim.LastAttacker = Attacker;
            var source = EffID == EffectID.eid_Death ? Attacker : reflector;
            victim.Death(message, source);
            if (source == null) return;
            victim.Space.DoEvent(EventID.event_Killed, victim, null, source);
            if (reflector != null || source.IsPlayer) Reward(source, victim);
        }

        protected void Damage(NWCreature victim, int damage, string deathMessage)
        {
            // PostDeath reads LastAttacker inside ApplyDamage. Second Life may
            // still prevent a lethal hit, in which case preserve the prior attack.
            var previous = victim.LastAttacker;
            if (damage >= victim.HPCur) victim.LastAttacker = Attacker;
            try {
                victim.ApplyDamage(damage, DamageKind.Radiation, reflector, deathMessage);
                if (reflector != null && victim.State == CreatureState.Dead) Reward(reflector, victim);
            } finally {
                if (victim.State != CreatureState.Dead) victim.LastAttacker = previous;
            }
        }

        // Fire and Fire Vision resolve defenses on the beam path before rolling damage.
        protected void FireHit(NWCreature victim, int damage)
        {
            GlobalVars.nwrHost.ShowText(victim, BaseLocale.Format(RS.rs_CreatureIncinerated, new object[]{ victim.Name }));
            Damage(victim, damage, BaseLocale.GetStr(RS.rs_BurntToCrisp));
        }

        protected bool Defended(NWCreature target, ref bool travel)
        {
            if (target.State == CreatureState.Dead) return true;
            if (target.GetAbility(AbilityID.Ab_RayReflect) > 0 ||
                target.GetItemByEquipmentKind(BodypartType.bp_LHand)?.Entry.Sign == "MirrorShield") {
                travel = false;
                string message = reflector != null ? BaseLocale.GetStr(RS.rs_RayDissipates)
                    : target.IsPlayer ? BaseLocale.GetStr(RS.rs_YouReflectRay)
                    : BaseLocale.Format(RS.rs_RayReflected, new object[]{ target.Name });
                GlobalVars.nwrHost.ShowText(target, message);
                reflector ??= target;
                return true;
            }
            if (target.GetAbility(AbilityID.Ab_RayAbsorb) > 0) {
                travel = false;
                int missing = target.HPMax_Renamed - target.HPCur;
                if (missing > 0) target.HPCur += Math.Min(missing, Math.Max(1, target.HPMax_Renamed / 10));
                GlobalVars.nwrHost.ShowText(target, target.IsPlayer ? BaseLocale.GetStr(RS.rs_YouAbsorbEnergy)
                    : BaseLocale.Format(RS.rs_RayAbsorbed, new object[]{ target.Name }));
                return true;
            }
            return !target.HasAffect(EffID);
        }
    }
}
