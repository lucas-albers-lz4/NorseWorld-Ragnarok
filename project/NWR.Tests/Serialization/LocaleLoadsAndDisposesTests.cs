using System.IO;
using NUnit.Framework;
using NWR.Database;
using NWR.Game;
using ZRLib.Core;

namespace NWR.Tests.Serialization
{
    [TestFixture]
    public class LocaleLoadsAndDisposesTests
    {
        // The library caches strings across worlds. Simulate the first launch
        // even when another fixture already loaded a working English locale.
        private sealed class ColdLocale : BaseLocale
        {
            public static void ClearTexts()
            {
                InitList(RS.rs_Last + 1);
            }
        }

        [Test]
        public void VillageConversationsAndNestedQuestSurviveLiveLanguageChanges()
        {
            using var game = TestHost.CreateGameSpace(null);
            var locale = new Locale();
            DialogEntry Dialog(int id) => ((CreatureEntry)GlobalVars.nwrDB.GetEntry(id)).Dialog;
            void Check(string fate, string quest)
            {
                Assert.AreEqual(4, Dialog(GlobalVars.cid_Jarl).ConversationsCount);
                Assert.AreEqual(3, Dialog(GlobalVars.cid_Merchant).ConversationsCount);
                var guard = Dialog(GlobalVars.cid_Guardsman).GetConversation(1);
                Assert.AreEqual(fate, guard.Name);
                Assert.IsTrue(string.IsNullOrEmpty(guard.GetTopic(0).Action));
                var offer = Dialog(GlobalVars.cid_Oldman).GetConversation(4);
                Assert.AreEqual(quest, offer.Name);
                var task = offer.GetTopic(0);
                Assert.AreEqual("NPC.hasItem('DemonBane')", task.Condition);
                var reward = task.GetTopic(1);
                Assert.AreEqual("NPC.isFieldCleared()", reward.Condition);
                Assert.AreEqual("NPC.transferItem(player, 'DemonBane');", reward.Action);
            }
            Check("Fate", "A task");
            try {
                Assert.IsTrue(locale.SetLang("Русский"));
                Check("Судьба", "Задание");
            } finally {
                Assert.IsTrue(locale.SetLang("English"));
            }
            Check("Fate", "A task");
        }

        [Test]
        public void FailedLanguageSwitchLeavesEarlierTextsAndNamesIntact()
        {
            using var game = TestHost.CreateGameSpace(null);
            string dir = Path.Combine(NWResourceManager.GetAppPath(), Locale.LANGS_FOLDER);
            var locale = new Locale();
            var russian = locale.GetLang(locale.FindLang("Русский"));
            string prefix = "trial" + System.Guid.NewGuid().ToString("N");
            russian.Prefix = prefix;
            string db = Path.Combine(dir, prefix + "_db.xml");
            string texts = Path.Combine(dir, prefix + "_texts.xml");
            string dialogue = Path.Combine(dir, prefix + "_dlg_oldman.xml");
            string english = BaseLocale.GetStr(RS.rs_New);
            void Reject()
            {
                Assert.IsFalse(locale.SetLang("Русский"));
                Assert.AreEqual("viking", game.FindDataEntry("Viking").Name);
                Assert.AreEqual(english, BaseLocale.GetStr(RS.rs_New));
            }
            try {
                File.Copy(Path.Combine(dir, "ru_db.xml"), db);
                Reject(); // Missing texts must not leave the database in Russian.
                File.WriteAllText(texts, "<Texts>");
                Reject();
                File.WriteAllText(texts, "<Texts><RS ID='1'><Text>Новая</Text></RS></Texts>");
                Reject();
                File.Copy(Path.Combine(dir, "ru_texts.xml"), texts, true);
                foreach (string file in Directory.GetFiles(dir, "ru_dlg_*.xml"))
                    File.Copy(file, Path.Combine(dir, prefix + Path.GetFileName(file).Substring(2)));
                Assert.IsTrue(locale.SetLang("Русский"));
                Assert.IsTrue(locale.SetLang("English"));
                File.WriteAllText(dialogue, "<Dialog>");
                Reject();
                File.Delete(dialogue);
                Reject();
                File.Copy(Path.Combine(dir, "ru_dlg_oldman.xml"), dialogue);
                File.WriteAllText(db, "<RDB/>");
                Reject();
                File.Copy(Path.Combine(dir, "ru_db.xml"), db, true);
                russian.Prefix = "ru";
                Assert.IsTrue(locale.SetLang("Русский"));
                Assert.AreEqual("викинг", game.FindDataEntry("Viking").Name);
                Assert.AreEqual("Новая", BaseLocale.GetStr(RS.rs_New));
            } finally {
                File.Delete(db);
                File.Delete(texts);
                foreach (string file in Directory.GetFiles(dir, prefix + "_dlg_*.xml")) File.Delete(file);
                Assert.IsTrue(locale.SetLang("English"));
            }
        }

        [Test]
        public void SharedTextReaderAllowsColdStartWithBifrostDeathMessage()
        {
            string dir = Path.Combine(NWResourceManager.GetAppPath(), Locale.LANGS_FOLDER);
            ColdLocale.ClearTexts();
            Assert.IsNull(BaseLocale.GetStr(RS.rs_BifrostFlameDeath));
            using (File.OpenRead(Path.Combine(dir, "en_texts.xml")))
            using (var game = TestHost.CreateGameSpace(null)) {
                Assert.Greater(game.LayersCount, 0);
                Assert.AreEqual("The flames of Bifrost consume Svein instantly.",
                    BaseLocale.Format(RS.rs_BifrostFlameDeath, "Svein"));
            }
        }

        [Test]
        public void SharedReadersAllowLanguageListAndDatabaseLoad()
        {
            string dir = Path.Combine(NWResourceManager.GetAppPath(), Locale.LANGS_FOLDER);
            using (File.OpenRead(Path.Combine(dir, "langs.xml")))
            using (File.OpenRead(Path.Combine(dir, "en_db.xml")))
            using (var game = TestHost.CreateGameSpace(null)) {
                Assert.AreEqual("viking", game.FindDataEntry("Viking").Name);
            }
        }

        [Test]
        public void LockedEnglishDatabaseDoesNotLeaveAnUntranslatedWorld()
        {
            CheckLockedLocaleFile("en_db.xml");
        }

        [Test]
        public void LockedEnglishTextsDoNotLeaveAnUntranslatedWorld()
        {
            CheckLockedLocaleFile("en_texts.xml");
        }

        private static void CheckLockedLocaleFile(string fileName)
        {
            string path = Path.Combine(NWResourceManager.GetAppPath(), Locale.LANGS_FOLDER, fileName);
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None)) {
                var error = Assert.Throws<System.InvalidOperationException>(() => TestHost.CreateGameSpace(null));
                StringAssert.Contains("English", error.Message);
                Assert.IsNull(GlobalVars.nwrGame);
                Assert.IsNull(GlobalVars.nwrDB);
                Assert.IsNull(GameSpace.Instance);
            }

            var game = TestBootstrap.EnsureGame(null);
            Assert.Greater(game.LayersCount, 0);
            Assert.AreEqual("viking", game.FindDataEntry("Viking").Name);
        }

        [Test]
        public void LooseResourcesRemainReadableAcrossArchiveChanges()
        {
            string archive = Path.Combine(NWResourceManager.GetAppPath(), "Ragnarok.rfa");
            CheckLooseResources();
            if (File.Exists(archive)) {
                // Never move, replace or delete an existing archive.
                CheckLooseResources();
                return;
            }

            byte[] marker = { 0x52, 0x46, 0x41 };
            var created = new FileStream(archive, FileMode.CreateNew, FileAccess.Write);
            try {
                using (created) {
                    created.Write(marker, 0, marker.Length);
                }
                CheckLooseResources();
                CheckLooseResources();
                CollectionAssert.AreEqual(marker, File.ReadAllBytes(archive));
            } finally {
                File.Delete(archive);
                NWResourceManager.Load();
            }
            CheckLooseResources();
        }

        private static void CheckLooseResources()
        {
            NWResourceManager.Load();
            const string database = "RDatabase.xml";
            Assert.IsTrue(NWResourceManager.HasStream(database));
            string path = Path.Combine(NWResourceManager.GetAppPath(), "resources", database);
            using (Stream stream = NWResourceManager.LoadStream(database)) {
                Assert.IsNotNull(stream);
                Assert.IsFalse(stream.CanWrite);
                Assert.AreEqual(new FileInfo(path).Length, stream.Length);
                Assert.AreNotEqual(-1, stream.ReadByte());
                Assert.IsTrue(NWResourceManager.HasStream(database), "Allow simultaneous readers");
            }
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None)) {
                Assert.IsFalse(NWResourceManager.HasStream(database));
                Assert.IsNull(NWResourceManager.LoadStream(database));
            }
            Assert.IsTrue(NWResourceManager.HasStream("/fields/Field_Asgard00.var"));
            Assert.IsFalse(NWResourceManager.HasStream("/fields/__absent.var"));
            Assert.IsNull(NWResourceManager.LoadStream("/fields/__absent.var"));
            Assert.IsFalse(NWResourceManager.HasStream("bad\0file"));
            Assert.IsNull(NWResourceManager.LoadStream("bad\0file"));
        }

        [Test]
        public void DatabaseLoadReleasesResourceBeforeAnotherWorldStarts()
        {
            NWResourceManager.Load();
            string path = Path.Combine(NWResourceManager.GetAppPath(), "resources", "RDatabase.xml");
            using (var database = new NWDatabase()) {
                for (int i = 0; i < 2; ++i) {
                    database.LoadXML("RDatabase.xml");
                    Assert.IsNotNull(database.FindEntryBySign("Viking"));
                    AssertExclusiveOpen(path, "NWDatabase.LoadXML");
                }
            }
        }

        // Change one field in memory without replacing the installed database.
        private sealed class MalformedDatabase : ZRLib.Engine.ResourceManager, System.IDisposable
        {
            private readonly ZRLib.Engine.ResourceManager previous = Instance;
            private readonly System.Xml.XmlDocument database = new System.Xml.XmlDocument();

            public MalformedDatabase(string sign, string field, string value = "invalid")
            {
                using (var input = LoadStream("RDatabase.xml")) {
                    database.Load(input);
                }
                database.SelectSingleNode("/RDB/Entries/Entry[@Sign='" + sign + "']/" + field).InnerText = value;
                fInstance = this;
            }

            protected override Stream LoadStreamInternal(string fileName)
            {
                if (fileName != "RDatabase.xml") return null;
                var stream = new MemoryStream();
                database.Save(stream);
                stream.Position = 0;
                return stream;
            }

            public void Dispose()
            {
                fInstance = previous;
            }
        }

        [Test]
        public void MalformedVikingStopsStartupBeforePreparingEntries()
        {
            CheckMalformedEntry("Viking", "Speed");
        }

        [Test]
        public void MalformedRaiseMagicDoesNotStartAWorldWithoutThePotion()
        {
            CheckMalformedEntry("Potion_RaiseMagic", "Price");
        }

        private static void CheckMalformedEntry(string sign, string field)
        {
            using (TestHost.CreateGameSpace(null))
            using (new MalformedDatabase(sign, field)) {
                using (var optional = new NWDatabase()) {
                    optional.LoadXML("RDatabase.xml");
                    Assert.IsNull(optional.FindEntryBySign(sign));
                    Assert.IsNotNull(optional.FindEntryBySign("Ring_Ashes"));
                }

                var error = CheckInvalidDatabase(sign);
                Assert.IsInstanceOf<System.FormatException>(error.InnerException);
            }

            var retry = TestBootstrap.EnsureGame(null);
            Assert.Greater(retry.LayersCount, 0);
            Assert.AreEqual("viking", retry.FindDataEntry("Viking").Name);
            Assert.IsNotNull(retry.FindDataEntry(sign));
        }

        [Test]
        public void DuplicateGuidDoesNotReplaceVikingBeforePreparingEntries()
        {
            CheckDuplicateGuid("Viking", "Alchemist");
        }

        [Test]
        public void DuplicateGuidDoesNotSilentlyReplaceRaiseMagic()
        {
            CheckDuplicateGuid("Potion_RaiseMagic", "Potion_SecondLife");
        }

        private static void CheckDuplicateGuid(string original, string replacement)
        {
            int id;
            using (var game = TestHost.CreateGameSpace(null)) {
                id = game.FindDataEntry(original).GUID;
            }

            using (new MalformedDatabase(replacement, "@GUID", id.ToString())) {
                using (var optional = new NWDatabase()) {
                    optional.LoadXML("RDatabase.xml");
                    Assert.IsNull(optional.FindEntryBySign(original));
                    Assert.AreEqual(replacement, optional.GetEntry(id).Sign);
                }

                var error = CheckInvalidDatabase(original);
                StringAssert.Contains("GUID " + id, error.Message);
                StringAssert.Contains(replacement, error.Message);
            }

            var retry = TestBootstrap.EnsureGame(null);
            Assert.AreEqual(id, retry.FindDataEntry(original).GUID);
            Assert.AreNotEqual(id, retry.FindDataEntry(replacement).GUID);
        }

        private static InvalidDataException CheckInvalidDatabase(string sign)
        {
            var error = Assert.Throws<InvalidDataException>(() => {
                using (var game = new NWGameSpace(null)) {
                    System.Console.WriteLine("Started with {0} layers, {1} present: {2}",
                        game.LayersCount, sign, game.FindDataEntry(sign) != null);
                }
            });
            StringAssert.Contains("RDatabase.xml", error.Message);
            StringAssert.Contains(sign, error.Message);
            Assert.IsNull(GlobalVars.nwrGame);
            Assert.IsNull(GlobalVars.nwrDB);
            Assert.IsNull(GameSpace.Instance);
            return error;
        }

        [Test]
        public void LockedDatabaseStopsStartupAndAllowsNextWorld()
        {
            string path = Path.Combine(NWResourceManager.GetAppPath(), "resources", "RDatabase.xml");
            var previous = TestHost.CreateGameSpace(null);
            var previousDb = GlobalVars.nwrDB;
            Assert.Greater(previousDb.EntriesCount, 0);
            using (previous)
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None)) {
                var error = Assert.Throws<IOException>(() => TestHost.CreateGameSpace(null));
                StringAssert.Contains("RDatabase.xml", error.Message);
                StringAssert.Contains("LoadXML", error.StackTrace);
                Assert.IsNull(GlobalVars.nwrGame);
                Assert.IsNull(GlobalVars.nwrDB);
                Assert.IsNull(GameSpace.Instance);
            }

            // The failed replacement cleared the global database reference.
            Assert.AreEqual(0, previousDb.EntriesCount);
            var game = TestBootstrap.EnsureGame(null);
            Assert.Greater(game.LayersCount, 0);
            Assert.AreEqual("viking", game.FindDataEntry("Viking").Name);
        }

        [Test]
        public void LocaleLoadsAndDisposesStreams()
        {
            string langsPath = Path.Combine(
                NWResourceManager.GetAppPath(),
                Locale.LANGS_FOLDER,
                "langs.xml"
            );
            string dbPath = Path.Combine(
                NWResourceManager.GetAppPath(),
                Locale.LANGS_FOLDER,
                "en_db.xml"
            );
            string textsPath = Path.Combine(
                NWResourceManager.GetAppPath(),
                Locale.LANGS_FOLDER,
                "en_texts.xml"
            );
            Assert.IsTrue(File.Exists(langsPath), "langs.xml not found at " + langsPath);
            Assert.IsTrue(File.Exists(dbPath), "en_db.xml not found at " + dbPath);
            Assert.IsTrue(File.Exists(textsPath), "en_texts.xml not found at " + textsPath);

            // First load opens the registry, database, texts and conversations.
            Assert.AreEqual("viking", TestHost.CreateGameSpace(null).FindDataEntry("Viking").Name);

            // Idempotent re-load — succeeds only if the first load released
            // all handles. On Windows an un-disposed FileStream blocks
            // re-open; on Linux Mono's fcntl locks enforce FileShare, so
            // an unclosed handle would also throw.
            Assert.AreEqual("viking", TestHost.CreateGameSpace(null).FindDataEntry("Viking").Name);

            // Direct verification for EACH reachable site: open the file
            // with exclusive sharing (FileShare.None). If the corresponding
            // FileStream was not disposed, the open throws IOException.
            // Wrapped in DoesNotThrow for Linux configs that don't enforce
            // fcntl locks (the re-load assertion above is the primary guard).
            //
            // KNOWN LIMITATION (verified 2026-08-10, Mono 6.12): Mono DOES
            // enforce FileShare.None while a stream is alive, but an
            // undisposed local becomes unreachable at method end and the GC
            // may finalize it (releasing the handle) before this assertion
            // runs — so a leaked-but-unreachable stream can pass here.
            // The deterministic disposal guarantee comes from the `using`
            // patterns in Locale.cs (verified by code review); these
            // assertions are a best-effort regression smoke for live leaks.
            foreach (string file in Directory.GetFiles(Path.GetDirectoryName(langsPath), "en_dlg_*.xml"))
                AssertExclusiveOpen(file, "English dialogue");
            AssertExclusiveOpen(langsPath, "Language registry");
            AssertExclusiveOpen(dbPath, "Localized database");
            AssertExclusiveOpen(textsPath, "Language texts");
        }

        private static void AssertExclusiveOpen(string path, string site)
        {
            Assert.DoesNotThrow(() => {
                using (var fs = new FileStream(
                    path, FileMode.Open, FileAccess.Read, FileShare.None)) {
                    Assert.IsTrue(fs.CanRead, site + ": stream not readable");
                }
            }, site + ": file is still held open after load");
        }
    }
}
