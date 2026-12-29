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

using System.IO;
using ZRLib.Core;
using ZRLib.Map;
using NWR.Creatures;
using NWR.Game.Types;

namespace NWR.Universe
{
    public sealed class NWTile : BaseTile
    {
        public ushort FogID;
        public ushort FogExtID;
        public sbyte FogAge;

        // RGT already stores one state byte. ZRLib uses bits 1, 2 and 4.
        // Keep the marker out of runtime States so it never reveals an unseen tile.
        private const int CoveredPitFlag = 8;
        public bool CoveredGrynrPit;
        public bool Trap_Discovered;
        public int Lake_LiquidID;

        // runtime
        public NWCreature CreaturePtr;
        public byte ScentAge;
        public NWCreature ScentTrail;

        // Removing or destroying the covering trap exposes the pit. A second
        // trap goes through AddTrap instead and leaves the marker intact.
        public void ReplaceTerrain(ushort foreground)
        {
            if (CoveredGrynrPit) RevealGrynrPit();
            else Foreground = foreground;
        }

        internal void RevealGrynrPit()
        {
            CoveredGrynrPit = false;
            Trap_Discovered = false;
            Foreground = PlaceID.pid_SmallPit;
        }

        public override void Assign(BaseTile source)
        {
            base.Assign(source);
            NWTile srcTile = (NWTile)source;

            FogID = srcTile.FogID;
            FogExtID = srcTile.FogExtID;
            FogAge = srcTile.FogAge;

            CoveredGrynrPit = srcTile.CoveredGrynrPit;
            Trap_Discovered = srcTile.Trap_Discovered;
            Lake_LiquidID = srcTile.Lake_LiquidID;

            // runtime
            //this.CreaturePtr;
            //this.ScentAge;
            //this.ScentTrail;
        }

        public void LoadFromStream(BinaryReader  stream, FileVersion version)
        {
            Background = StreamUtils.ReadWord(stream);
            Foreground = StreamUtils.ReadWord(stream);
            States = StreamUtils.ReadByte(stream);
            CoveredGrynrPit = HasState(CoveredPitFlag);
            ExcludeState(CoveredPitFlag);

            // extData begin
            FogID = StreamUtils.ReadWord(stream);
            FogAge = StreamUtils.ReadSByte(stream);

            Trap_Discovered = StreamUtils.ReadBoolean(stream);
            Lake_LiquidID = StreamUtils.ReadInt(stream);

            // runtime init
            FogExtID = 0;
            // extData end

            // runtime init
            BackgroundExt = 0;
            ForegroundExt = 0;
            CreaturePtr = null;
        }

        public void SaveToStream(BinaryWriter stream, FileVersion version)
        {
            StreamUtils.WriteWord(stream, Background);
            StreamUtils.WriteWord(stream, Foreground);
            StreamUtils.WriteByte(stream, (byte)(States | (CoveredGrynrPit ? CoveredPitFlag : 0)));

            // extData begin
            StreamUtils.WriteWord(stream, FogID);
            StreamUtils.WriteSByte(stream, FogAge);

            StreamUtils.WriteBoolean(stream, Trap_Discovered);
            StreamUtils.WriteInt(stream, Lake_LiquidID);
            // extData end
        }
    }
}
