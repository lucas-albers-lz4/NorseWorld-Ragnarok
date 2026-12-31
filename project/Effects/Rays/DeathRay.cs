/*
 *  "NorseWorld: Ragnarok", a roguelike game for PCs.
 *  Copyright (C) 2002-2008, 2014 by Serg V. Zhdanovskih.
 *
 *  This file is part of "NorseWorld: Ragnarok".
 *
 *  This program is free software: you can redistribute it and/or modify
 *  it under the terms of the GNU General Public License as published by
 *  the Free Software Foundation, either version 3 of the License, or
 *  (at your option) any later version.
 *
 *  This program is distributed in the hope that it will be useful,
 *  but WITHOUT ANY WARRANTY; without even the implied warranty of
 *  MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 *  GNU General Public License for more details.
 *
 *  You should have received a copy of the GNU General Public License
 *  along with this program.  If not, see <http://www.gnu.org/licenses/>.
 */

using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Database;
using ZRLib.Core;

namespace NWR.Effects.Rays
{
    public sealed class DeathRay : MagicRay
    {
        public override void TileProc(int x, int y, ref bool travel)
        {
            Step(x, y);
            if (Field.IsBarrier(x, y)) {
                travel = false;
                return;
            }

            var target = (NWCreature)Field.FindCreature(x, y);
            if (target == null || Defended(target, ref travel)) return;

            // Active defenses redirect or stop the beam even on immune creatures.
            RaceID race = target.Entry.Race;
            if ((race != RaceID.crDefault && race != RaceID.crHuman) ||
                target.State == CreatureState.Undead || target.Entry.Flags.Contains(CreatureFlags.esUndead)) return;

            var life = target.Effects.FindEffectByID(EffectID.eid_Immortal);
            if (life != null) {
                target.Space.ShowText(target, BaseLocale.GetStr(RS.rs_SecondLife));
                target.Effects.Remove(life);
                return;
            }

            Kill(target, Reflected ? null : Creature);
        }

        private static void Kill(NWCreature victim, NWCreature attacker)
        {
            // PostDeath reads LastAttacker synchronously, including soul capture.
            victim.LastAttacker = attacker;
            string message = victim.IsPlayer ? BaseLocale.GetStr(RS.rs_KilledByDeathRay)
                : BaseLocale.Format(RS.rs_TheXIsDestroyed, new object[]{ victim.Name });
            victim.Death(message, attacker);
            victim.Space.DoEvent(EventID.event_Killed, victim, null, attacker);
            if (attacker != null && attacker.IsPlayer && !victim.IsPlayer) {
                attacker.Experience += attacker.GetAttackExp(victim);
                attacker.KnowIt(victim.CLSID);
            }
        }
    }
}
