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
 *  along with program.  If not, see <http://www.gnu.org/licenses/>.
 */

using System;
using System.Collections.Generic;
using System.IO;
using SDL2;

namespace NWR.Game
{
    internal static class OggChunkLoader
    {
        public const int TargetFrequency = 44100;
        public const int TargetChannels = 2;

        private static readonly Dictionary<string, IntPtr> fCache = new Dictionary<string, IntPtr>(StringComparer.OrdinalIgnoreCase);

        public static IntPtr LoadChunk(string path, bool cache)
        {
            if (string.IsNullOrEmpty(path)) {
                return IntPtr.Zero;
            }

            string key = Path.GetFullPath(path);
            IntPtr cached;
            if (cache && fCache.TryGetValue(key, out cached)) {
                return cached;
            }

            // Mix_LoadWAV also decodes Vorbis into the open mixer format.
            IntPtr chunk = SDL_mixer.Mix_LoadWAV(path);
            if (chunk != IntPtr.Zero && cache) {
                fCache[key] = chunk;
            }
            return chunk;
        }

        public static void FreeAll()
        {
            foreach (IntPtr chunk in fCache.Values) {
                if (chunk != IntPtr.Zero) {
                    SDL_mixer.Mix_FreeChunk(chunk);
                }
            }
            fCache.Clear();
        }
    }
}
