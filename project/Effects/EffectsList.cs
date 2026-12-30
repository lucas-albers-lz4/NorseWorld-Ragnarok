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
using ZRLib.Core;

namespace NWR.Effects
{
    public sealed class EffectsList : EntityList<Effect>
    {
        private int fClearVersion;

        public EffectsList(object owner, bool ownsObjects)
            : base(owner)
        {
        }

        public override void Clear()
        {
            base.Clear();
            fClearVersion++;
        }

        public override int Add(Effect effect)
        {
            Effect ef = FindEffectByID((EffectID)effect.CLSID);
            int result;
            if (ef == null || !ef.Assign(effect)) {
                result = base.Add(effect);
            } else {
                effect.Dispose();
                result = IndexOf(ef);
            }
            return result;
        }

        public Effect FindEffectByID(EffectID eid)
        {
            int num = Count;
            for (int i = 0; i < num; i++) {
                Effect ef = this[i];
                if (ef.CLSID == (int)eid) {
                    return ef;
                }
            }

            return null;
        }

        public int EffectBySource(GameEntity source)
        {
            int num = Count;
            for (int i = 0; i < num; i++) {
                if (this[i].Source == source) {
                    return i;
                }
            }

            return -1;
        }

        public void Execute()
        {
            try {
                int clearVersion = fClearVersion;
                // A hit can consume Second Life or drop multiple worn items.
                // Visit each original effect once in reverse order, skipping removals.
                int count = Count;
                Effect[] pending = null;
                if (count > 1) {
                    pending = new Effect[count];
                    for (int i = 0; i < count; i++) pending[i] = this[i];
                }

                for (int i = count - 1; i >= 0; i--) {
                    Effect eff = pending == null ? this[i] : pending[i];
                    if ((i >= Count || this[i] != eff) && IndexOf(eff) < 0) continue;

                    eff.Execute();

                    // Lycanthropy clears the old effects and adds Prowling. Even a valid
                    // index now refers to a new effect whose first tick is next turn.
                    if (clearVersion != fClearVersion) {
                        return;
                    }

                    if (eff.Action != EffectAction.ea_Instant) {
                        if (eff.Duration > 0) {
                            int oldDuration = eff.Duration;
                            EffectID eid = (EffectID)eff.CLSID;

                            EffectFlags flags = EffectsData.dbEffects[(int)eid].Flags;
                            if (flags.Contains(EffectFlags.ep_Decrease)) {
                                eff.Duration--;
                            } else if (flags.Contains(EffectFlags.ep_Increase)) {
                                eff.Duration++;
                            }

                            eff.Magnitude = (int)Math.Round((float)eff.Magnitude * ((float)eff.Duration / (float)oldDuration));

                            if (eff.Source == null && eff.Duration == 0) {
                                // The callback may have shifted this effect to another slot.
                                Remove(eff);
                            }
                        }
                    }
                }
            } catch (Exception ex) {
                Logger.Write("EffectsList.execute(): " + ex.Message);
            }
        }
    }
}
