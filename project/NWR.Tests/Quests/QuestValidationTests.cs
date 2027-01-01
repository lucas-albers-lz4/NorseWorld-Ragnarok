using System.IO;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Quests;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;

namespace NWR.Tests.Quests
{
    [TestFixture]
    public class QuestValidationTests
    {
        private const int MaxHandinTurns = 40;

        private static string FindRepoRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int i = 0; i < 8; i++) {
                if (File.Exists(Path.Combine(dir, "play-cs.sh"))) {
                    return dir;
                }
                dir = Path.GetFullPath(Path.Combine(dir, ".."));
            }
            return Directory.GetCurrentDirectory();
        }

        internal static MainQuest RequireQuest(NWGameSpace game, int artefactId)
        {
            for (int i = 0; i < game.QuestsCount; i++) {
                MainQuest mq = game.GetQuest(i) as MainQuest;
                if (mq != null && mq.ArtefactID == artefactId) {
                    return mq;
                }
            }
            Assert.Fail("missing MainQuest for artefact " + artefactId);
            return null;
        }

        private static NWGameSpace ReloadSlot8(string repoRoot)
        {
            NWGameSpace game = HarnessBootstrap.Init(repoRoot);
            SaveLoadScenarios.CopyFixtureToSlot(repoRoot, "slot8", SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            Assert.AreEqual(6, game.QuestsCount);
            return game;
        }

        private static void AssertComplete(NWGameSpace game, int artefact, int deity, string label)
        {
            Assert.AreEqual(CreatureState.Alive, game.Player.State, label);
            Assert.Greater(game.Player.HPCur, 0, label);
            Assert.IsNull(game.Player.Items.FindByCLSID(artefact), label + " still in pack");
            NWCreature recipient = game.FindCreature(deity);
            Assert.IsNotNull(recipient, label + " missing recipient");
            Item delivered = (Item)recipient.Items.FindByCLSID(artefact);
            Assert.IsNotNull(delivered, label + " missing from recipient");
            Assert.AreSame(recipient, delivered.Owner, label + " wrong item owner");
            if (deity == GlobalVars.cid_Hela) {
                Assert.AreEqual(GlobalVars.cid_Thokk, delivered.Bonus, label + " lost Thokk");
            }
            Assert.AreEqual(QuestItemState.Completed, game.CheckQuestItem(artefact, deity), label);
            MainQuest quest = RequireQuest(game, artefact);
            Assert.AreEqual(deity, quest.DeityID, label);
            Assert.AreEqual(QuestItemState.Completed, quest.Stage, label);
            Assert.IsTrue(quest.IsComplete, label);
        }

        private static void CheckHandin(string sign, string recipient)
        {
            string repoRoot = FindRepoRoot();
            NWGameSpace game = ReloadSlot8(repoRoot);
            int artefact = game.FindDataEntry(sign).GUID;
            int deity = game.FindDataEntry(recipient).GUID;
            Assert.IsFalse(RequireQuest(game, artefact).IsComplete, sign + " already complete");

            // Use the starting ring when present so the pack contains only one quest item.
            Item item = (Item)game.Player.Items.FindByCLSID(artefact)
                ?? TestWorld.SpawnItem(game.Player, sign, 1, true);
            Assert.IsNotNull(item, sign);
            if (deity == GlobalVars.cid_Hela) {
                item.Bonus = GlobalVars.cid_Thokk;
                // Hela can attack during the same turn as the hand-in.
                game.Player.AddEffect(EffectID.eid_Invulnerable, ItemState.is_Normal,
                    EffectAction.ea_Persistent, 10, "");
            }
            TestWorld.PlaceCreatureNearPlayer(game, deity);
            Assert.AreEqual(QuestItemState.Founded, game.CheckQuestItem(artefact, deity), sign);
            for (int turn = 0; turn < MaxHandinTurns; turn++) {
                TestWorld.RunTurns(game, 1);
                Assert.AreEqual(CreatureState.Alive, game.Player.State, sign + " hero died during hand-in");
                if (RequireQuest(game, artefact).IsComplete) {
                    break;
                }
            }
            AssertComplete(game, artefact, deity, sign + " before save");
            game.SaveGame(SaveLoadScenarios.TestSlot);
            game.Dispose();
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);

            game = HarnessBootstrap.Init(repoRoot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            LogAssert.RequireLogMarkers(HarnessBootstrap.LogPath, "playerLoad(): ok", "terrainsLoad(): ok", "journalLoad(): ok");
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            Assert.AreEqual(6, game.QuestsCount, sign);
            AssertComplete(game, artefact, deity, sign + " after reload");
        }

        private const int Slot = SaveLoadScenarios.TestSlot;

        private static void DeliverGungnir(NWGameSpace game)
        {
            int id = GlobalVars.iid_Gungnir;
            int odin = GlobalVars.cid_Odin;
            Assert.AreEqual(QuestItemState.Completed,
                TestWorld.HandInArtefact(game, "Gungnir", id, odin, MaxHandinTurns));
            AssertComplete(game, id, odin, "delivered");
        }

        private static Item DropGungnir(NWGameSpace game)
        {
            int id = GlobalVars.iid_Gungnir;
            int odin = GlobalVars.cid_Odin;
            var recipient = game.FindCreature(odin);
            var spear = recipient.FindItem("Gungnir");
            recipient.Death("Staged Ragnarok casualty", null);
            Assert.AreEqual(VolatileState.Destroyed, game.GetVolatileState(odin));
            Assert.AreSame(spear, game.Player.CurrentField.Items.FindByCLSID(id));
            Assert.AreEqual(QuestItemState.None, game.CheckQuestItem(id, odin));
            Assert.IsTrue(RequireQuest(game, id).IsComplete);
            Assert.AreEqual(QuestItemState.Completed, RequireQuest(game, id).Stage);
            return spear;
        }

        [Test]
        public void Journal_LocalizesAllStagesOfTheSameDelivery()
        {
            using var game = ReloadSlot8(FindRepoRoot());
            var quest = RequireQuest(game, GlobalVars.iid_Gungnir);
            var host = (TestHost)GlobalVars.nwrHost;
            var locale = new Locale();
            StringAssert.Contains("Quest", quest.Description);
            StringAssert.Contains("received", quest.Description);
            TestWorld.SpawnItem(game.Player, "Gungnir", 1, true);
            StringAssert.Contains("item found", quest.Description);
            try {
                Assert.IsTrue(locale.SetLang("Русский"));
                host.LangExt = "ru";
                StringAssert.Contains("предмет найден", quest.Description);
                StringAssert.Contains(game.GetDataEntry(quest.ArtefactID).Name, quest.Description);
                TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_Odin);
                for (int i = 0; i < MaxHandinTurns && !quest.IsComplete; i++)
                    TestWorld.RunTurns(game, 1);
                StringAssert.Contains("передан Одину", quest.Description);
            } finally {
                host.LangExt = "en";
                Assert.IsTrue(locale.SetLang("English"));
            }
            StringAssert.Contains("delivered to Odin", quest.Description);
            Assert.IsTrue(quest.IsComplete);
        }

        [Test]
        public void JournalReadAfterOdinsDeath_PreservesDelivery()
        {
            using (var game = ReloadSlot8(FindRepoRoot())) {
                DeliverGungnir(game);
                var quest = RequireQuest(game, GlobalVars.iid_Gungnir);
                string delivered = quest.Description;
                DropGungnir(game);
                Assert.AreEqual(delivered, quest.Description);
                Assert.AreEqual(QuestItemState.Completed, quest.Stage);
                Assert.IsTrue(quest.IsComplete);
            }
        }

        [Test]
        public void PickingUpDroppedGungnir_DoesNotReopenDelivery()
        {
            using (var game = ReloadSlot8(FindRepoRoot())) {
                DeliverGungnir(game);
                var spear = DropGungnir(game);
                var hero = game.Player;
                hero.TransferTo(hero.LayerID, hero.Field.X, hero.Field.Y, spear.PosX, spear.PosY,
                    StaticData.MapArea, true, false);
                hero.PickupItem(spear);
                Assert.AreSame(spear, hero.FindItem("Gungnir"));
                Assert.IsNull(hero.CurrentField.Items.FindByCLSID(spear.CLSID));
                Assert.AreEqual(QuestItemState.Founded, game.CheckQuestItem(spear.CLSID, GlobalVars.cid_Odin));
                var quest = RequireQuest(game, spear.CLSID);
                Assert.AreEqual(QuestItemState.Completed, quest.Stage);
                Assert.IsTrue(quest.IsComplete);
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                Assert.IsNotNull(game.Player.FindItem("Gungnir"));
                Assert.AreEqual(QuestItemState.Completed, RequireQuest(game, GlobalVars.iid_Gungnir).Stage);
                Assert.IsTrue(RequireQuest(game, GlobalVars.iid_Gungnir).IsComplete);
            }
        }

        [Test]
        public void ReloadAfterOdinsDeath_KeepsDeliveryAndGroundItemSeparate()
        {
            string root = FindRepoRoot();
            BSLib.ExtPoint drop;
            using (var game = ReloadSlot8(root)) {
                DeliverGungnir(game);
                // A living recipient is enough evidence in the legacy format.
                game.SaveGame(Slot);
                using (var reader = new BinaryReader(File.OpenRead(NWGameSpace.GetSaveFile(NWGameSpace.SAVEFILE_TERRAINS, Slot)))) {
                    var header = new FileHeader();
                    header.Read(reader);
                    Assert.AreEqual(21, header.Version.Revision);
                }
                game.LoadGame(Slot);
                AssertComplete(game, GlobalVars.iid_Gungnir, GlobalVars.cid_Odin, "legacy reload");
                drop = DropGungnir(game).Location;
                // No journal read or turn between the drop and the save.
                game.SaveGame(Slot);
            }
            using (var game = HarnessBootstrap.Init(root)) {
                game.LoadGame(Slot);
                int id = GlobalVars.iid_Gungnir;
                Assert.AreEqual(drop, game.Player.CurrentField.Items.FindByCLSID(id).Location);
                Assert.AreEqual(QuestItemState.None, game.CheckQuestItem(id, GlobalVars.cid_Odin));
                var quest = RequireQuest(game, id);
                Assert.AreEqual(QuestItemState.Completed, quest.Stage);
                Assert.IsTrue(quest.IsComplete);
                Assert.IsFalse(RequireQuest(game, GlobalVars.iid_Mjollnir).IsComplete);
                Assert.IsFalse(game.IsRagnarok);
                SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", Slot);
                game.LoadGame(Slot);
                Assert.AreEqual(QuestItemState.None, RequireQuest(game, id).Stage);
                Assert.IsFalse(RequireQuest(game, id).IsComplete);
            }
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void AnotherGodTakesGungnir_DeliveryAndReportedVictorySurviveReload()
        {
            using (new SeededEngine(59))
            using (var game = ReloadSlot8(FindRepoRoot())) {
                DeliverGungnir(game);
                var spear = DropGungnir(game);
                var heimdall = game.FindCreature(GlobalVars.cid_Heimdall);
                var hero = game.Player;
                heimdall.TransferTo(hero.LayerID, hero.Field.X, hero.Field.Y,
                    spear.PosX, spear.PosY, StaticData.MapArea, true, false);
                heimdall.PickupItem(spear);
                Assert.AreSame(spear, heimdall.FindItem("Gungnir"));
                game.DoRagnarok();
                foreach (int id in new[] { GlobalVars.cid_Jormungand, GlobalVars.cid_Garm,
                        GlobalVars.cid_Loki, GlobalVars.cid_Surtr, GlobalVars.cid_Fenrir }) {
                    game.FindCreature(id).Death("Staged Ragnarok casualty", null);
                }
                var host = (TestHost)GlobalVars.nwrHost;
                TestWorld.RunTurns(game, 1);
                CollectionAssert.AreEqual(new[] { EventID.event_Victory }, host.RagnarokOutcomes);
                host.RagnarokOutcomes.Clear();

                // The extended terrain record also includes the older event and NPC data.
                game.BifrostCollapsed = true;
                var thokk = game.FindCreature(GlobalVars.cid_Thokk);
                thokk.ProwlingBegin(EffectID.eid_Lycanthropy);
                int layer = thokk.LayerID;
                var field = thokk.Field;
                var tile = thokk.Location;
                var image = thokk.ProwlImage;
                Assert.IsNotNull(image);
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                Assert.IsTrue(game.IsRagnarok);
                Assert.IsTrue(game.BifrostCollapsed);
                var wolf = (NWCreature)game.GetField(layer, field.X, field.Y).FindCreature(tile.X, tile.Y);
                Assert.AreEqual(GlobalVars.cid_Werewolf, wolf.CLSID);
                CollectionAssert.AreEqual(image, wolf.ProwlImage);
                Assert.IsNotNull(game.FindCreature(GlobalVars.cid_Heimdall).FindItem("Gungnir"));
                Assert.AreEqual(QuestItemState.None, game.CheckQuestItem(GlobalVars.iid_Gungnir, GlobalVars.cid_Odin));
                Assert.IsTrue(RequireQuest(game, GlobalVars.iid_Gungnir).IsComplete);
                TestWorld.RunTurns(game, 1);
                Assert.IsEmpty(host.RagnarokOutcomes);
            }
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void DeliveryByte_RejectsUnknownBitsAndTruncation()
        {
            string root = FindRepoRoot();
            string path = NWGameSpace.GetSaveFile(NWGameSpace.SAVEFILE_TERRAINS, Slot);
            using (var game = ReloadSlot8(root)) {
                DeliverGungnir(game);
                DropGungnir(game);
                game.SaveGame(Slot);
            }
            using (var reader = new BinaryReader(File.OpenRead(path))) {
                var header = new FileHeader();
                header.Read(reader);
                Assert.AreEqual(24, header.Version.Revision);
                reader.BaseStream.Seek(-1, SeekOrigin.End);
                Assert.AreEqual(32, reader.ReadByte(), "Gungnir bit");
            }
            using (var stream = File.OpenWrite(path)) {
                stream.Seek(-1, SeekOrigin.End);
                stream.WriteByte(0x60);
            }
            using (var game = HarnessBootstrap.Init(root)) {
                Assert.Throws<InvalidDataException>(() => game.LoadGame(Slot));
            }
            using (var stream = File.OpenWrite(path)) {
                stream.SetLength(stream.Length - 1);
            }
            using (var game = HarnessBootstrap.Init(root)) {
                Assert.Throws<EndOfStreamException>(() => game.LoadGame(Slot));
            }
        }

        [Test]
        public void ThorWaitsUntilEquippedMjollnirCanBeRemoved()
        {
            var game = ReloadSlot8(FindRepoRoot());
            Player hero = game.Player;
            hero.RemoveItem(hero.PrimaryWeapon);
            int unarmed = hero.DBMax;
            Item hammer = TestWorld.SpawnItem(hero, "Mjollnir", 1, true);
            hero.WearItem(hammer);
            Assert.AreSame(hammer, hero.PrimaryWeapon);
            int armed = hero.DBMax;
            Assert.Greater(armed, unarmed);
            hammer.State = ItemState.is_Cursed;
            int thor = GlobalVars.cid_Thor;
            TestWorld.PlaceCreatureNearPlayer(game, thor);
            TestWorld.RunTurns(game, 3);
            Assert.AreSame(hero, hammer.Owner);
            Assert.AreSame(hammer, hero.PrimaryWeapon);
            Assert.AreEqual(armed, hero.DBMax);
            Assert.AreEqual(QuestItemState.Founded, game.CheckQuestItem(hammer.CLSID, thor));

            hammer.State = ItemState.is_Normal;
            TestWorld.PlaceCreatureNearPlayer(game, thor);
            for (int turn = 0; turn < MaxHandinTurns && hammer.Owner == hero; turn++) {
                TestWorld.RunTurns(game, 1);
            }
            AssertComplete(game, hammer.CLSID, thor, "uncursed hammer");
            Assert.AreEqual(unarmed, hero.DBMax);
            Assert.IsTrue(hero.CanBeUsed(hero.FindItem("Mace")));
        }

        [Test]
        public void SoundGjall_HeimdallCannotTakeItFromAnotherFieldDuringBattle()
        {
            using (new SeededEngine(58))
            using (var game = ReloadSlot8(FindRepoRoot())) {
                var player = game.Player;
                var horn = TestWorld.SpawnItem(player, "Gjall", 1, true);
                game.DoPlayerAction(CreatureAction.caItemUse, horn.UID);
                game.ProcessGameStep();
                Assert.IsTrue(game.IsRagnarok);
                Assert.AreSame(player, horn.Owner);

                // Asgard gets turns during the battle even while the hero is
                // in Midgard. Align local coordinates on two different maps.
                var god = game.FindCreature(GlobalVars.cid_Heimdall);
                Assert.IsNotNull(god);
                var battlefield = god.CurrentField;
                Assert.AreEqual(GlobalVars.Land_Vigrid, battlefield.LandID);
                var tile = god.GetNearestPlace(player.Location, 1, true);
                Assert.IsFalse(tile.IsEmpty);
                god.TransferTo(god.LayerID, god.Field.X, god.Field.Y, tile.X, tile.Y,
                    StaticData.MapArea, true, false);
                Assert.AreNotSame(player.CurrentField, god.CurrentField);
                Assert.AreSame(god, battlefield.FindCreature(tile.X, tile.Y));
                TestWorld.RunTurns(game, 2);
                Assert.AreSame(player, horn.Owner);
                Assert.AreSame(horn, player.Items.FindByCLSID(horn.CLSID));
                Assert.IsNull(god.Items.FindByCLSID(horn.CLSID));
                Assert.AreEqual(QuestItemState.Founded, game.CheckQuestItem(horn.CLSID, god.CLSID));
                Assert.IsFalse(RequireQuest(game, horn.CLSID).IsComplete);

                // The same recipient can still accept the horn on the hero's map.
                Assert.AreSame(god, TestWorld.PlaceCreatureNearPlayer(game, god.CLSID));
                TestWorld.RunTurns(game, 2);
                AssertComplete(game, horn.CLSID, god.CLSID, "local Gjall delivery");
            }
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void Gjall_Heimdall_PersistsAfterReload()
        {
            CheckHandin("Gjall", "Heimdall");
        }

        [Test]
        public void Mjollnir_Thor_PersistsAfterReload()
        {
            CheckHandin("Mjollnir", "Thor");
        }

        [Test]
        public void DwarvenArm_Tyr_PersistsAfterReload()
        {
            CheckHandin("DwarvenArm", "Tyr");
        }

        [Test]
        public void Mimming_Freyr_PersistsAfterReload()
        {
            CheckHandin("Mimming", "Freyr");
        }

        [Test]
        public void Gungnir_Odin_PersistsAfterReload()
        {
            CheckHandin("Gungnir", "Odin");
        }

        [Test]
        public void SoulTrappingRing_Hela_PersistsAfterReload()
        {
            CheckHandin("Ring_SoulTrapping", "Hela");
        }
    }
}
