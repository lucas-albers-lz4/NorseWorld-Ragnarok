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
using System.Reflection;
using ZRLib.Core;
using ZRLib.Engine;

namespace NWR.Game
{
    public sealed class NWResourceManager : ResourceManager
    {
        private const string RES_FOLDER = "resources/";

        // Load can run repeatedly in one process. Cap both log traffic and retained names.
        private const int MaxFileErrors = 8;
        private static readonly HashSet<string> ReportedFiles = new HashSet<string>();
        private static bool archiveReported;

        public static string GetAppPath()
        {
            // A packaged host may have no assembly path or a read-only install directory.
            if (AppContext.GetData("NWR.DataRoot") is string root)
                return Path.GetFullPath(root) + Path.DirectorySeparatorChar;
            Module[] mods = Assembly.GetExecutingAssembly().GetModules();
            string fn = mods[0].FullyQualifiedName;
            return Path.GetDirectoryName(fn) + Path.DirectorySeparatorChar;
        }

        public static void Load()
        {
            fInstance = new NWResourceManager();
            if (!archiveReported && File.Exists(GetAppPath() + "Ragnarok.rfa")) {
                archiveReported = true;
                Logger.Write("Ignoring unsupported Ragnarok.rfa. Loading loose files from " + GetAppPath() + RES_FOLDER);
            }
        }

        public static void Close()
        {
        }

        public static bool HasStream(string fileName)
        {
            using (Stream stream = OpenResource(fileName)) {
                return stream != null;
            }
        }

        protected override Stream LoadStreamInternal(string fileName)
        {
            return OpenResource(fileName);
        }

        private static Stream OpenResource(string fileName)
        {
            // Field templates can start with "/fields/". Keep them under resources/.
            try {
                return File.OpenRead(GetAppPath() + RES_FOLDER + fileName);
            } catch (FileNotFoundException) {
                return null; // Optional resources, including field variations.
            } catch (DirectoryNotFoundException) {
                return null;
            } catch (IOException ex) {
                ReportFileError(fileName, ex);
            } catch (UnauthorizedAccessException ex) {
                ReportFileError(fileName, ex);
            } catch (ArgumentException ex) {
                ReportFileError("<invalid path>", ex);
            } catch (NotSupportedException ex) {
                ReportFileError("<unsupported path>", ex);
            }
            return null;
        }

        private static void ReportFileError(string fileName, Exception ex)
        {
            lock (ReportedFiles) {
                if (ReportedFiles.Count < MaxFileErrors && ReportedFiles.Add(fileName)) {
                    Logger.Write("Cannot read resource " + fileName + " (" + ex.GetType().Name + "): " + ex.Message);
                }
            }
        }

        public static BaseImage LoadImage(BaseScreen screen, string fileName, int transColor)
        {
            BaseImage result = null;

            try {
                BaseImage image = screen.CreateImage();
                Stream stm = LoadStream(fileName);
                if (stm != null) {
                    try {
                        image.LoadFromStream(stm, transColor);
                        result = image;
                    } finally {
                        stm.Close();
                    }
                }
            } catch (IOException ex) {
                ReportFileError(fileName, ex);
            }

            return result;
        }
    }
}
