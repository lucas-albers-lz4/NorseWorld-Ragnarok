/*
 *  "NorseWorld: Ragnarok", a roguelike game for PCs.
 *  Copyright (C) 2002-2008, 2014, 2020 by Serg V. Zhdanovskih.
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
using System.IO;
using BSLib;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Universe;
using ZRLib.Core;

namespace NWR.Effects
{
    public enum EffectAction
    {
        ea_Instant,
        ea_Persistent,
        ea_EachTurn,
        ea_RandomTurn,
        ea_LastTurn
    }


    public enum InvokeMode
    {
        im_Use,
        im_reserved,
        im_UseBegin,
        im_UseEnd,
        im_ItSelf,
        im_FinAction
    }


    public class Effect : GameEntity
    {
        public EffectAction Action;
        public int Duration;
        public int Magnitude;
        public object Source;

        public Effect(GameSpace space, object owner, EffectID eID, object source, EffectAction actionKind, int duration, int magnitude)
            : base(space, owner)
        {
            CLSID = (int)eID;
            Action = actionKind;
            Duration = duration;
            Magnitude = magnitude;
            Source = source;
        }

        public override string Desc
        {
            get {
                return "";
            }
        }

        public override string Name
        {
            get {
                int eid = CLSID;
                return BaseLocale.GetStr(EffectsData.dbEffects[eid].NameRS);
            }
        }

        public override byte SerializeKind
        {
            get {
                byte result;
                if (Source == null) {
                    result = StaticData.SID_EFFECT;
                } else {
                    result = 0;
                }
                return result;
            }
        }

        public override bool Assign(GameEntity entity)
        {
            Effect eff = (Effect)entity;

            if (CLSID == (int)EffectID.eid_Poisoned && eff.CLSID == CLSID && Source == null && eff.Source == null) {
                // Another dose cannot postpone death or trigger a second death.
                Duration = Math.Min(Duration, eff.Duration);
                return true;
            }

            bool result = (EffectsData.dbEffects[eff.CLSID].Flags.Contains(EffectFlags.ef_Cumulative)) && Source == null && eff.Source == null;

            if (result) {
                Duration += eff.Duration;
                Magnitude += eff.Magnitude;
            }

            return result;
        }

        private static bool CanChooseLanding(NWCreature creature, int land)
        {
            if (!creature.IsPlayer || creature.Effects.FindEffectByID(EffectID.eid_LocusMastery) == null ||
                creature.Effects.FindEffectByID(EffectID.eid_Sleep) != null) return false;

            // Asgard comprises Valhalla and Vigrid. The ring limits only
            // the choice of destination, never the relocation itself.
            return land != GlobalVars.Land_Valhalla && land != GlobalVars.Land_Vigrid &&
                land != GlobalVars.Land_Bifrost && land != GlobalVars.Land_Nidavellir &&
                land != GlobalVars.Land_Niflheim && land != GlobalVars.Land_Ocean &&
                land != GlobalVars.Land_GiollRiver && land != GlobalVars.Land_Armory &&
                land != GlobalVars.Land_Jotenheim && land != GlobalVars.Land_MimerRealm;
        }

        public void Execute()
        {
            try {
                bool exec = false;
                InvokeMode mode = InvokeMode.im_ItSelf;

                switch (Action) {
                    case EffectAction.ea_Instant:
                        // dummy
                        break;

                    case EffectAction.ea_Persistent:
                        exec = (Duration == 1);
                        mode = InvokeMode.im_FinAction;
                        break;

                    case EffectAction.ea_EachTurn:
                        exec = true;
                        break;

                    case EffectAction.ea_RandomTurn:
                        exec = AuxUtils.Chance(10);
                        break;

                    case EffectAction.ea_LastTurn:
                        exec = (Duration == 1);
                        break;
                }

                if (exec) {
                    EffectID eid = (EffectID)CLSID;

                    if (this is MapEffect effect) {
                        EffectExt ext = effect.Ext;
                        InvokeEffect(eid, null, Source, mode, EffectAction.ea_Instant, ext);
                    } else {
                        NWCreature creature = (NWCreature)Owner;
                        NWField field = creature.CurrentField;
                        if (field == null) {
                            return;
                        }
                        if (eid == EffectID.eid_Relocation && CanChooseLanding(creature, field.LandID)) {
                            EffectExt ext = new EffectExt();
                            ext.ReqParams = new EffectParams(EffectParams.ep_Place);
                            GlobalVars.nwrHost.InitTarget(EffectID.eid_Relocation, Source, mode, ext);
                        } else {
                            InvokeMode useMode = mode;
                            if (eid == EffectID.eid_Relocation && mode == InvokeMode.im_ItSelf) {
                                useMode = InvokeMode.im_Use;
                            }
                            creature.UseEffect(eid, Source, useMode, null);
                        }
                    }
                }
            } catch (Exception ex) {
                Logger.Write("Effect.execute(): " + ex.Message);
            }
        }

        public override void LoadFromStream(BinaryReader stream, FileVersion version)
        {
            base.LoadFromStream(stream, version);

            Action = (EffectAction)(StreamUtils.ReadByte(stream));
            Duration = StreamUtils.ReadInt(stream);
            Magnitude = StreamUtils.ReadInt(stream);
        }

        public override void SaveToStream(BinaryWriter stream, FileVersion version)
        {
            base.SaveToStream(stream, version);

            StreamUtils.WriteByte(stream, (byte)Action);
            StreamUtils.WriteInt(stream, Duration);
            StreamUtils.WriteInt(stream, Magnitude);
        }

        public static int GetDuration(EffectID effectID, ItemState state, bool Inv)
        {
            // A shorter Venom countdown makes the dose more dangerous.
            // Use the documented range for all states, including blessed potions.
            if (effectID == EffectID.eid_Poisoned) state = ItemState.is_Normal;
            if (Inv) {
                if (state != ItemState.is_Blessed) {
                    if (state == ItemState.is_Cursed) {
                        state = ItemState.is_Blessed;
                    }
                } else {
                    state = ItemState.is_Cursed;
                }
            }
            MNXRange r = EffectsData.dbEffects[(int)effectID].Duration;
            float f = StaticData.dbItemStates[(int)state].Factor;
            return RandomHelper.GetBoundedRnd((int)(long)Math.Round(r.Min * (double)f), (int)(long)Math.Round(r.Max * (double)f));
        }

        public static int GetMagnitude(EffectID effectID)
        {
            MNXRange r = EffectsData.dbEffects[(int)effectID].Magnitude;
            return RandomHelper.GetBoundedRnd(r.Min, r.Max);
        }

        public static bool InitParams(EffectID effectID, LocatedEntity creature, object source, InvokeMode invokeMode, ref EffectExt  refExt)
        {
            if (refExt == null) {
                refExt = new EffectExt();
            }

            refExt.ReqParams = EffectsData.dbEffects[(int)effectID].ReqParams;
            ICheckProc proc = EffectsData.dbEffectProcs[(int)effectID].Check;
            proc?.Invoke(effectID, (NWCreature)creature, source, invokeMode, refExt);

            return refExt.Valid;
        }

        public static void InvokeEffect(EffectID effectID, LocatedEntity creature, object source, InvokeMode invokeMode, EffectAction action, EffectExt ext)
        {
            if (effectID == EffectID.eid_None) {
                return;
            }

            try {
                ItemState state;
                if (source != null && source is Item) {
                    state = ((Item)source).State;
                } else {
                    state = ItemState.is_Normal;
                }

                bool valid = (ext == null || ext.Valid);
                if (valid) {
                    IEffectProc proc = EffectsData.dbEffectProcs[(int)effectID].Proc;
                    proc?.Invoke(effectID, (NWCreature)creature, source, state, invokeMode, ext);
                }

                if (creature != null) {
                    try {
                        GameEvent @event = new GameEvent(GameSpace.Instance, null);
                        @event.CLSID = (int)effectID;
                        @event.SetPos(creature.PosX, creature.PosY);
                        GlobalVars.nwrHost.DoEvent(EventID.event_EffectSound, null, null, @event);
                        @event.Dispose();
                    } catch (Exception sfxEx) {
                        Logger.Write("Effect.invokeEffect() sound: " + sfxEx.Message);
                    }
                }
            } catch (Exception ex) {
                //EffectsData.dbEffects[(int)effectID]
                string msg = "Effect.invokeEffect(): " + effectID;
                if (creature != null) {
                    msg = msg + "/" + ((NWCreature)creature).Entry.Sign;
                }
                if (source != null && source is Item item) {
                    msg = msg + "/" + item.Entry.Sign;
                }
                msg = msg + ", " + ex.Message;
                Logger.Write(msg);
            }
        }
    }
}
