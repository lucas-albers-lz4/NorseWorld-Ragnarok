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
using System.Collections.Generic;
using System.IO;
using BSLib;
using NWR.Game.Types;
using NWR.Items;
using NWR.Universe;

namespace NWR.Game
{
    public sealed partial class NWGameSpace
    {
        private const ushort DiggingRevision = 26;

        private sealed class DigJob
        {
            internal NWField.Shaft Shaft;
            internal int Total, Worked;

            internal bool At(NWField field, ExtPoint point, bool up)
            {
                return Shaft.From == field && Shaft.Start.Equals(point) && Shaft.Up == up;
            }
        }

        // Only the work belongs to the world. The current tool and the
        // decision to keep swinging are never restored from a save.
        private readonly List<DigJob> fDigJobs = new List<DigJob>();
        private DigJob fDigging;
        private Item fPick;

        public bool IsDigging => fDigging != null;
        public int DiggingTurnsLeft => IsDigging ? fDigging.Total - fDigging.Worked : 0;

        // Manual swings can show the same progress whether or not a
        // nearby threat interrupted automatic digging after the tick.
        public int DiggingTurnsLeftHere(bool up)
        {
            var job = fDigJobs.Find(j => j.At(fPlayer.CurrentField, fPlayer.Location, up));
            return job == null ? 0 : job.Total - job.Worked;
        }

        public void PauseDigging()
        {
            // Escape may be processed between queuing a swing and the game tick.
            if (IsDigging && TurnState == TurnState.Done) TurnState = TurnState.Wait;
            fDigging = null;
            fPick = null;
        }

        private void ClearDigging()
        {
            PauseDigging();
            fDigJobs.Clear();
        }

        private bool CanDig(Item pick)
        {
            return GlobalVars.nwrHost.GameState != GameState.gsWorldGen && fPlayer.State != CreatureState.Dead &&
                !fPlayer.Prowling && fPlayer.HasTurn() && !HasForcedTurns() &&
                pick.CLSID == GlobalVars.iid_PickAxe && fPlayer.CanReachTool(pick);
        }

        internal bool BeginDigging(Item pick, bool up)
        {
            if (!CanDig(pick)) return false;
            PruneDigging();
            var field = fPlayer.CurrentField;
            var start = fPlayer.Location;
            var job = fDigJobs.Find(j => j.At(field, start, up));
            if (job == null) {
                var shaft = field.PlanShaft(start, up);
                if (shaft == null) return false;
                job = new DigJob { Shaft = shaft };
            }
            fDigging = job;
            fPick = pick;
            return true;
        }

        private bool NearEnemy()
        {
            var creatures = fPlayer.CurrentField.Creatures;
            for (int i = 0; i < creatures.Count; i++) {
                var other = creatures[i];
                if (other == fPlayer || other.State == CreatureState.Dead || other.Mercenary ||
                    Math.Abs(other.PosX - fPlayer.PosX) > 2 || Math.Abs(other.PosY - fPlayer.PosY) > 2) continue;
                // Chaotic reactions roll randomly. Treat the uncertainty as
                // danger without consuming any of the next turn's randomness.
                if (other.Alignment.GetLC() == AlignmentEx.am_Mask_Chaotic || other.IsEnemy(fPlayer)) return true;
            }
            return false;
        }

        private void PruneDigging()
        {
            for (int i = fDigJobs.Count - 1; i >= 0; i--) {
                var job = fDigJobs[i];
                if (job.Shaft.Valid()) continue;
                if (job == fDigging) PauseDigging();
                fDigJobs.RemoveAt(i);
            }
        }

        private void CheckDigging()
        {
            PruneDigging();
            if (IsDigging && (TurnState != TurnState.Wait || !CanDig(fPick) || NearEnemy())) PauseDigging();
        }

        public void ContinueDigging()
        {
            if (!IsDigging || TurnState != TurnState.Wait) return;
            CheckDigging();
            if (IsDigging) TurnState = TurnState.Done;
        }

        // Called once per committed action, immediately before the normal
        // clock, hunger, effects and creature turn. Never on a forced skip.
        private bool WorkOnShaft()
        {
            var job = fDigging;
            var shaft = job.Shaft;
            if (!CanDig(fPick) || shaft.From != fPlayer.CurrentField ||
                    !shaft.Start.Equals(fPlayer.Location) || !shaft.Valid()) {
                PauseDigging();
                PruneDigging();
                return false;
            }
            if (job.Worked == 0) {
                // Snapshot the effort once, when the first swing costs a turn.
                int strength = fPlayer.Strength;
                int bonus = strength >= 30 ? 2 : strength >= 20 ? 1 : 0;
                job.Total = Math.Max(10, RandomHelper.GetBoundedRnd(10, 20) - bonus);
                fDigJobs.Add(job);
            }
            if (++job.Worked == job.Total) {
                shaft.Open();
                fDigJobs.Remove(job);
                PauseDigging();
            }
            return true;
        }

        // The RGT already contains both fields' terrain. Rebuild the
        // validated plan against those tiles before accepting saved work.
        private void SaveDigging(BinaryWriter writer)
        {
            writer.Write(fDigJobs.Count);
            foreach (var job in fDigJobs) {
                var shaft = job.Shaft;
                writer.Write(shaft.From.Layer.EntryID);
                writer.Write((byte)shaft.From.Coords.X);
                writer.Write((byte)shaft.From.Coords.Y);
                writer.Write((byte)shaft.Start.X);
                writer.Write((byte)shaft.Start.Y);
                writer.Write(shaft.Up);
                writer.Write((byte)shaft.End.X);
                writer.Write((byte)shaft.End.Y);
                writer.Write((byte)job.Total);
                writer.Write((byte)job.Worked);
            }
        }

        private void LoadDigging(BinaryReader reader, ushort revision)
        {
            int count = reader.ReadInt32();
            if (count < 0 || (revision == DiggingRevision && count == 0) ||
                    reader.BaseStream.Length - reader.BaseStream.Position != count * 13L)
                throw new InvalidDataException("Invalid excavation count");
            for (int i = 0; i < count; i++) {
                var field = GetField(reader.ReadInt32(), reader.ReadByte(), reader.ReadByte());
                var start = new ExtPoint(reader.ReadByte(), reader.ReadByte());
                int direction = reader.ReadByte();
                var end = new ExtPoint(reader.ReadByte(), reader.ReadByte());
                int total = reader.ReadByte(), worked = reader.ReadByte();
                bool up = direction == 1;
                var shaft = field?.PlanShaft(start, up, end);
                if (shaft == null || direction > 1 || total < 10 || total > 20 || worked < 1 ||
                        worked >= total || fDigJobs.Exists(j => j.At(field, start, up)))
                    throw new InvalidDataException("Invalid excavation");
                fDigJobs.Add(new DigJob { Shaft = shaft, Total = total, Worked = worked });
            }
        }
    }
}
