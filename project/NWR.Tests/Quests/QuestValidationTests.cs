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
