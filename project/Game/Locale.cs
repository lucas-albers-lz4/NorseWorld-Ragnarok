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
using System.Xml;
using NWR.Creatures.Brain;
using NWR.Database;
using ZRLib.Core;

namespace NWR.Game
{
    public sealed class Locale : BaseLocale
    {
        public class LangRec
        {
            public string Name;
            public string Prefix;

            public LangRec(string name, string prefix)
            {
                Name = name;
                Prefix = prefix;
            }
        }

        public const string LANGS_FOLDER = "languages";

        private static string LangFile(string fileName)
        {
            return Path.Combine(NWResourceManager.GetAppPath(), LANGS_FOLDER, fileName);
        }

        static Locale()
        {
            InitList(RS.rs_Last + 1);
        }

        private List<LangRec> fLangs;

        public Locale()
        {
            fLangs = new List<LangRec>();
            LoadLangs();
        }

        public LangRec GetLang(int index)
        {
            if (index >= 0 && index < fLangs.Count) {
                return fLangs[index];
            } else {
                return null;
            }
        }

        public int LangsCount
        {
            get {
                return fLangs.Count;
            }
        }

        public int FindLang(string langName)
        {
            for (int i = 0; i < fLangs.Count; i++) {
                if (fLangs[i].Name == langName) {
                    return i;
                }
            }
            return -1;
        }

        public bool SetLang(string name)
        {
            int idx = FindLang(name);
            if (idx < 0) return false;

            // Names and strings are shared across worlds. Parse the entire pack
            // before replacing anything a running game can still read.
            var dialogs = new Dictionary<CreatureEntry, DialogEntry>();
            try {
                string prefix = fLangs[idx].Prefix;
                var texts = ReadTexts(LangFile(prefix + "_texts.xml"));
                var entries = LoadLangDB(LangFile(prefix + "_db.xml"));
                if (entries == null) return false;

                var names = new Dictionary<int, (string name, string desc, string morph)>();
                foreach (XmlElement el in entries.SelectNodes("Entry")) {
                    int id = int.Parse(el.GetAttribute("ID"));
                    string nameText = DataEntry.ReadElement(el, "Name");
                    if (GlobalVars.nwrDB.GetEntry(id) == null || string.IsNullOrWhiteSpace(nameText)) return false;
                    string desc = DataEntry.ReadElement(el, "Desc")
                        .Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ').Replace("  ", " ");
                    names.Add(id, (nameText, desc, DataEntry.ReadElement(el, "Morphology")));
                }

                var db = GlobalVars.nwrDB;
                for (int i = 0; i < db.EntriesCount; i++) {
                    var entry = db.GetEntry(i);
                    if (entry == null || entry.Kind == DataEntry.ek_EventHandler) continue;
                    if (!names.ContainsKey(i)) return false;
                    if (entry is CreatureEntry creature && !string.IsNullOrEmpty(creature.Dialog.ExternalFile)) {
                        string file = LangFile(prefix + creature.Dialog.ExternalFile);
                        var dialog = new DialogEntry { ExternalFile = creature.Dialog.ExternalFile };
                        dialogs.Add(creature, dialog);
                        var root = ReadXml(file);
                        if (root.Name != "Dialog") return false;
                        dialog.LoadXML(root, null, false);
                        if (dialog.ConversationsCount == 0) return false;
                    }
                }

                InitList(texts.Length);
                for (int i = 0; i < texts.Length; i++) LoadStr(i, texts[i]);
                foreach (var pair in names) {
                    var entry = db.GetEntry(pair.Key);
                    if (entry == null) continue;
                    entry.Name = pair.Value.name;
                    entry.Desc = pair.Value.desc;
                    entry.Morphology = pair.Value.morph;
                }
                foreach (var pair in dialogs) {
                    pair.Key.Dialog.Dispose();
                    pair.Key.Dialog = pair.Value;
                }
                dialogs.Clear();
                // Scripted conversations use string resources instead of XML.
                EitriBrain.RefreshDialog();
                VictimBrain.RefreshDialog();
                GlobalVars.nwrGame?.Player?.Memory?.RefreshDebts();
                return true;
            } catch (Exception ex) {
                Logger.Write("Locale.SetLang(): " + ex.Message);
                return false;
            } finally {
                foreach (var dialog in dialogs.Values) dialog.Dispose();
            }
        }

        private void LoadLangs()
        {
            using (var f = File.OpenRead(LangFile("langs.xml")))
            try {
                XmlDocument xmlDocument = new XmlDocument();
                xmlDocument.Load(f);

                XmlNode root = xmlDocument.DocumentElement;
                if (!root.Name.Equals("langs")) {
                    throw new Exception("Its not langs file!");
                }

                XmlNodeList nl = root.SelectNodes("lang");
                for (int i = 0; i < nl.Count; i++) {
                    XmlNode el = nl[i];
                    try {
                        string name = (el.Attributes["name"].InnerText);
                        string prefix = (el.Attributes["prefix"].InnerText);

                        fLangs.Add(new LangRec(name, prefix));
                    } catch (Exception ex) {
                        Logger.Write("Locale.loadLangs.1(): " + ex.Message);
                    }
                }
            } catch (Exception ex) {
                Logger.Write("Locale.loadLangs(): " + ex.Message);
            }
        }

        private static XmlElement ReadXml(string fileName)
        {
            var doc = new XmlDocument();
            using (var stream = File.OpenRead(fileName)) doc.Load(stream);
            return doc.DocumentElement;
        }

        private XmlNode LoadLangDB(string fileName)
        {
            return ReadXml(fileName).SelectSingleNode("/RDB/Entries");
        }

        private static string[] ReadTexts(string fileName)
        {
            var texts = new string[RS.rs_Last + 1];
            foreach (XmlElement el in ReadXml(fileName).SelectNodes("/Texts/RS")) {
                int id = int.Parse(el.GetAttribute("ID"));
                if (texts[id] != null || string.IsNullOrWhiteSpace(el["Text"]?.InnerText))
                    throw new InvalidDataException("Invalid text entry " + id);
                texts[id] = el["Text"].InnerText;
            }
            for (int id = 0; id < texts.Length; id++) {
                if (texts[id] == null && (id == RS.rs_New || id == RS.rs_Last || GetStr(id) != null))
                    throw new InvalidDataException("Missing text entry " + id);
            }
            return texts;
        }
    }
}
