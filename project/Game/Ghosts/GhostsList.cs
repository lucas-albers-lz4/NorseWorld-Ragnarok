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
using System.Collections.Generic;
using System.IO;
using BSLib;
using ZRLib.Core;

namespace NWR.Game.Ghosts
{
    public sealed class GhostsList : BaseObject
    {
        public static readonly FileHeader RGL_Header = new FileHeader(new char[]{ 'R', 'G', 'L' }, new FileVersion(1, 0));

        private static readonly FileHeader IdentityHeader = new FileHeader(RGL_Header.Sign, new FileVersion(1, 1));
        private ExtList<Ghost> fList;
        private string fFailedLoad;

        public GhostsList()
        {
            fList = new ExtList<Ghost>(true);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) {
                fList.Dispose();
                fList = null;
            }
            base.Dispose(disposing);
        }

        public Ghost GetGhost(int index)
        {
            Ghost result = null;
            if (index >= 0 && index < fList.Count) {
                result = fList[index];
            }
            return result;
        }

        public int GhostCount
        {
            get {
                return fList.Count;
            }
        }

        public void Add(Ghost ghost)
        {
            fList.Add(ghost);
        }

        public void Clear()
        {
            fList.Clear();
        }

        public void Delete(int index)
        {
            fList.Delete(index);
        }

        // A world may outlive its list or any particular ordering of it.
        internal void RemoveGhost(Guid id)
        {
            int match = -1;
            for (int i = 0; i < fList.Count; i++) {
                if (fList[i].GhostId != id) continue;
                if (match >= 0) return;
                match = i;
            }
            if (match >= 0) Delete(match);
        }

        private static void ValidateIdentities(ExtList<Ghost> ghosts)
        {
            var ids = new HashSet<Guid>();
            for (int i = 0; i < ghosts.Count; i++) {
                var ghost = ghosts[i];
                if (ghost == null || !ghost.Ghost || !ids.Add(ghost.GhostId)) {
                    throw new InvalidDataException("Invalid ghost identity");
                }
            }
        }

        public void Load(string fileName)
        {
            try {
                Clear();
                fFailedLoad = null;
                if (!File.Exists(fileName)) return;

                using (var dis = new BinaryReader(File.OpenRead(fileName)))
                using (var pending = new ExtList<Ghost>(true)) {
                    FileHeader header = new FileHeader();
                    header.Read(dis);
                    int cnt = StreamUtils.ReadInt(dis);
                    if (new string(header.Sign) != "RGL" || header.Version.Release != 1 ||
                            header.Version.Revision > 1 || cnt < 0) {
                        throw new InvalidDataException("Invalid ghost list header");
                    }
                    for (int i = 0; i < cnt; i++) {
                        Ghost ghost = new Ghost(null, null);
                        pending.Add(ghost);
                        ghost.LoadFromStream(dis, header.Version);
                    }
                    // 1.1 appends the IDs after all 1.0 records. Assign fresh
                    // identities to a legacy list until its next normal save.
                    for (int i = 0; i < cnt; i++) {
                        pending[i].GhostId = header.Version.Revision == 0 ? Guid.NewGuid() : new Guid(dis.ReadBytes(16));
                    }
                    ValidateIdentities(pending);
                    if (dis.BaseStream.Position != dis.BaseStream.Length) throw new InvalidDataException("Extra ghost data");
                    pending.OwnsObjects = false;
                    for (int i = 0; i < cnt; i++) Add(pending[i]);
                }
            } catch (Exception ex) {
                fFailedLoad = fileName;
                Logger.Write("GhostsList.load(): " + ex.Message);
            }
        }

        public void Save(string fileName)
        {
            try {
                // AppDone saves automatically. Preserve an unreadable list.
                if (fileName == fFailedLoad) return;
                ValidateIdentities(fList);
                int cnt = fList.Count;
                var header = cnt == 0 ? RGL_Header : IdentityHeader;
                using (var dos = new BinaryWriter(File.Create(fileName))) {
                    header.Write(dos);
                    StreamUtils.WriteInt(dos, cnt);
                    for (int i = 0; i < cnt; i++) {
                        Ghost ghost = fList[i];
                        ghost.SaveToStream(dos, header.Version);
                    }
                    for (int i = 0; i < cnt; i++) dos.Write(fList[i].GhostId.ToByteArray());
                }
            } catch (Exception ex) {
                Logger.Write("GhostsList.save(): " + ex.Message);
            }
        }
    }
}
