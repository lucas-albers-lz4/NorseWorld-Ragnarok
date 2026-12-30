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

using System.Collections.Generic;
using System.IO;
using NWR.Effects;
using NWR.Game;
using ZRLib.Core;
using ZRLib.Map;

namespace NWR.Universe
{
    public sealed class DungeonRoom : BaseRoom
    {
        public DungeonRoom(GameSpace space, object owner)
            : base(space, owner)
        {
        }

        internal void ScheduleCollapse(int turns)
        {
            Schedule(EffectID.eid_CrushRoof, EffectAction.ea_LastTurn, turns);
        }

        internal void ScheduleFlood(int turns)
        {
            Schedule(EffectID.eid_Flood, EffectAction.ea_EachTurn, turns);
        }

        private void Schedule(EffectID id, EffectAction action, int turns)
        {
            var effect = new MapEffect(Space, Map, id, null, action, turns, 0);
            effect.Ext = new EffectExt();
            effect.Ext.SetParam(EffectParams.ep_DunRoom, this);
            var effects = Map is NWField ? ((NWField)Map).Effects : ((NWLayer)Map).Effects;
            effects.Add(effect);
        }

        internal static bool HasRooms(AbstractMap map)
        {
            for (int i = 0; i < map.Features.Count; i++) {
                if (map.Features[i] is DungeonRoom) return true;
            }
            return false;
        }

        // Dungeon rooms have no legacy feature kind. Keep one table per owner
        // so a layer room crossing a field boundary is saved exactly once.
        internal static void SaveRooms(BinaryWriter writer, AbstractMap map, EffectsList effects, FileVersion version)
        {
            var rooms = new List<DungeonRoom>();
            for (int i = 0; i < map.Features.Count; i++) {
                if (map.Features[i] is DungeonRoom room) rooms.Add(room);
            }
            writer.Write(checked((ushort)rooms.Count));
            foreach (var room in rooms) {
                StreamUtils.WriteRect(writer, room.Area);
                writer.Write(checked((ushort)room.Doors.Count));
                foreach (var door in room.Doors) {
                    writer.Write(door.X);
                    writer.Write(door.Y);
                    writer.Write((byte)door.Dir);
                    writer.Write((byte)door.State);
                }
            }

            // Effects execute in reverse order. Keep interleaved timers in
            // their original list order, with room indices local to this map.
            var timers = new List<MapEffect>();
            for (int i = 0; i < effects.Count; i++) {
                if (effects[i] is MapEffect effect && (effect.CLSID == (int)EffectID.eid_CrushRoof ||
                        effect.CLSID == (int)EffectID.eid_Flood))
                    timers.Add(effect);
            }
            writer.Write(checked((ushort)timers.Count));
            foreach (var timer in timers) {
                var room = (DungeonRoom)timer.Ext.GetParam(EffectParams.ep_DunRoom);
                if (version.Revision >= NWGameSpace.FloodRevision)
                    writer.Write(checked((byte)timer.CLSID));
                writer.Write(checked((ushort)rooms.IndexOf(room)));
                writer.Write(timer.Duration);
            }
        }

        internal static void LoadRooms(BinaryReader reader, AbstractMap map, GameSpace space, FileVersion version)
        {
            int count = reader.ReadUInt16();
            var rooms = new List<DungeonRoom>();
            for (int i = 0; i < count; i++) {
                var area = StreamUtils.ReadRect(reader);
                if (!map.IsValid(area.Left, area.Top) || !map.IsValid(area.Right, area.Bottom) ||
                        area.Width < 3 || area.Height < 3)
                    throw new InvalidDataException("Invalid dungeon room");
                var room = new DungeonRoom(space, map) { Area = area };
                int doors = reader.ReadUInt16();
                for (int j = 0; j < doors; j++) {
                    int x = reader.ReadInt32(), y = reader.ReadInt32();
                    int direction = reader.ReadByte();
                    var state = (DoorState)reader.ReadByte();
                    // A generated passage can mark a door just outside the room.
                    if (!map.IsValid(x, y) || direction < Directions.DtNorth || direction > Directions.DtEast ||
                            state > DoorState.Opened)
                        throw new InvalidDataException("Invalid dungeon door");
                    room.AddDoor(x, y, direction, state);
                }
                map.Features.Add(room);
                rooms.Add(room);
            }
            int timers = reader.ReadUInt16();
            for (int i = 0; i < timers; i++) {
                var id = version.Revision >= NWGameSpace.FloodRevision
                    ? (EffectID)reader.ReadByte() : EffectID.eid_CrushRoof;
                int index = reader.ReadUInt16(), turns = reader.ReadInt32();
                if (index >= count || turns <= 0 || (id != EffectID.eid_CrushRoof && id != EffectID.eid_Flood))
                    throw new InvalidDataException("Invalid dungeon room timer");
                if (id == EffectID.eid_Flood) rooms[index].ScheduleFlood(turns);
                else rooms[index].ScheduleCollapse(turns);
            }
        }
    }
}
