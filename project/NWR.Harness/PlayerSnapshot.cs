using System;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;

namespace NWR.Harness
{
    public struct PlayerSnapshot
    {
        public string Name;
        public int HPCur;
        public int HPMax;
        public int ItemCount;
        public int LayerID;
        public int PosX;
        public int PosY;
        public int EffectCount;
        public int ArmorClass;
        public int DBMin;
        public int DBMax;

        public static PlayerSnapshot Capture(Player player)
        {
            return new PlayerSnapshot {
                Name = player.Name,
                HPCur = player.HPCur,
                HPMax = player.HPMax_Renamed,
                ItemCount = player.Items.Count,
                LayerID = player.LayerID,
                PosX = player.PosX,
                PosY = player.PosY,
                EffectCount = player.Effects.Count,
                ArmorClass = player.ArmorClass,
                DBMin = player.DBMin,
                DBMax = player.DBMax
            };
        }

        public void AssertMatches(PlayerSnapshot other, string label)
        {
            if (ArmorClass != other.ArmorClass || DBMin != other.DBMin || DBMax != other.DBMax) {
                throw new InvalidOperationException(string.Format(
                    "{0} equipment stats changed: armor {1} -> {2}, damage {3}-{4} -> {5}-{6}",
                    label, ArmorClass, other.ArmorClass, DBMin, DBMax, other.DBMin, other.DBMax));
            }
            if (Name != other.Name || HPCur != other.HPCur || HPMax != other.HPMax ||
                ItemCount != other.ItemCount || LayerID != other.LayerID ||
                PosX != other.PosX || PosY != other.PosY) {
                throw new InvalidOperationException(
                    label + " snapshot mismatch: " +
                    string.Format("name {0}/{1} hp {2}/{3} items {4}/{5} pos ({6},{7})/({8},{9})",
                        Name, other.Name, HPCur, other.HPCur, ItemCount, other.ItemCount,
                        PosX, PosY, other.PosX, other.PosY));
            }
        }
    }
}
