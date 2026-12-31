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

using System;
using BSLib;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Universe;

namespace NWR.Effects.Rays
{
    public sealed class BlackGemRay : EffectRay
    {
        public override void TileProc(int aX, int aY, ref bool  refContinue)
        {
            NWField f = Field;

            if (f.IsBarrier(aX, aY)) {
                refContinue = false;
            } else {
                Step(aX, aY);

                NWCreature c = (NWCreature)f.FindCreature(aX, aY);
                if (c != null && c.State != CreatureState.Dead && c.HPCur > 0) {
                    int before = c.HPCur;
                    int damage = Math.Min(before, RandomHelper.GetBoundedRnd(25, 40));
                    bool divertKill = Creature.IsPlayer && Creature.Space.SoulRingFor(c) != null;
                    c.ApplyDamage(damage, DamageKind.Physical, null, "");

                    // Dead targets can retain their pre-hit HP. Second Life can prevent the loss entirely.
                    bool killed = c.State == CreatureState.Dead;
                    int lost = killed ? before : before - c.HPCur;
                    int room = Creature.HPMax_Renamed - Creature.HPCur;
                    if (c != Creature && Creature.State != CreatureState.Dead && !(killed && divertKill) &&
                        lost > 0 && room > 0) {
                        Creature.HPCur += Math.Min(room, lost);
                    }
                }
                refContinue = (c == null);
            }
        }
    }
}
