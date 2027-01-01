using System.IO;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Creatures.Brain;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using ZRLib.Core;

namespace NWR.Tests.Effects
{
    [TestFixture]
    public class ProwlingEffectsTests
    {
        // Guide pp. 62–63. Stage the infection, XP marker and blessing. The
        // late drink requires walking back to recover the actual starting cure.
        [Test]
        public void CuringBeforeAndAfterTransformation_OnlyBlessedPreventsRelapseAfterReload()
        {
            foreach (bool transformed in new[] { false, true }) {
                CheckLycanthropyCure(transformed, blessed: false);
                CheckLycanthropyCure(transformed, blessed: true);
            }
        }

        private static void CheckLycanthropyCure(bool transformed, bool blessed)
        {
            const int slot = SaveLoadScenarios.TestSlot;
            SaveLoadScenarios.CopyFixtureToSlot(FindRepoRoot(), "slot8", slot);
            using (new SeededEngine(58)) {
                int turn;
                BSLib.ExtPoint start;
                using (var game = TravelTests.Load()) {
                    var hero = game.Player;
                    start = hero.Location;
                    hero.Experience = 37;
                    var cure = hero.FindItem("Potion_Curing");
                    Assert.IsNotNull(cure);
                    Assert.AreEqual(ItemState.is_Normal, cure.State);
                    if (blessed) cure.State = ItemState.is_Blessed;
                    hero.UseEffect(EffectID.eid_Lycanthropy, null, InvokeMode.im_Use, null);
                    Assert.AreEqual(EffectAction.ea_RandomTurn, hero.Effects.FindEffectByID(EffectID.eid_Lycanthropy).Action);
                    Assert.AreEqual("Mace", hero.PrimaryWeapon.Entry.Sign);
                    Assert.IsNull(hero.FindItem("Vial"));
                    FieldPlay.RequireControl(game);

                    if (transformed) RecoverStartingCure(game);

                    Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Lycanthropy));
                    turn = hero.Turn + 1;
                    game.DoPlayerAction(CreatureAction.caItemUse, cure.UID);
                    game.ProcessGameStep();
                    CheckCureResult(game, start, turn, transformed, blessed);
                    game.SaveGame(slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = TravelTests.Load()) {
                    CheckCureResult(game, start, turn, transformed, blessed);
                    var ring = QuestValidationTests.RequireQuest(game, GlobalVars.iid_SoulTrapping_Ring);
                    Assert.AreEqual(GlobalVars.cid_Hela, ring.DeityID);
                    Assert.AreEqual(transformed ? QuestItemState.None : QuestItemState.Founded, ring.Stage);
                    Assert.IsFalse(ring.IsComplete);

                    // A remaining infection must still be able to trigger.
                    using (new SeededEngine(14)) TestWorld.RunTurns(game, 1);
                    Assert.AreEqual(!blessed, game.Player.Prowling);
                    Assert.AreEqual(blessed ? TurnState.Wait : TurnState.Skip, game.TurnState);
                    Assert.AreEqual(blessed ? GlobalVars.cid_Viking : GlobalVars.cid_Werewolf, game.Player.CLSID);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        private static void RecoverStartingCure(NWGameSpace game)
        {
            var hero = game.Player;
            var start = hero.Location;
            var cure = hero.FindItem("Potion_Curing");
            int turn = hero.Turn;

            // Seed the infection roll, then shorten only the forced interval.
            using (new SeededEngine(14)) TestWorld.RunTurns(game, 1);
            Assert.AreEqual(GlobalVars.cid_Werewolf, hero.CLSID);
            Assert.IsTrue(hero.Prowling);
            Assert.AreEqual(TurnState.Skip, game.TurnState);
            Assert.AreEqual(0, hero.Items.Count);
            Assert.AreEqual(start, cure.Location);
            Assert.GreaterOrEqual(hero.CurrentField.Items.IndexOf(cure), 0);
            hero.Effects.FindEffectByID(EffectID.eid_Prowling).Duration = 1;
            game.ProcessGameStep();
            Assert.AreEqual(TurnState.Done, game.TurnState);
            game.ProcessGameStep();
            FieldPlay.RequireControl(game);
            Assert.AreEqual(GlobalVars.cid_Viking, hero.CLSID);
            Assert.IsFalse(hero.Prowling);
            Assert.AreEqual(0, hero.Items.Count);

            Assert.AreEqual(turn + 2, hero.Turn);
            int dir = Directions.GetDirByCoords(hero.PosX, hero.PosY, start.X, start.Y);
            game.DoPlayerAction(CreatureAction.caMove, dir);
            game.ProcessGameStep();
            FieldPlay.RequireControl(game);
            Assert.AreEqual(turn + 3, hero.Turn);
            Assert.AreEqual(start, hero.Location);
            game.DoPlayerAction(CreatureAction.caItemPickup, cure.UID);
            game.ProcessGameStep();
            FieldPlay.RequireControl(game);
            Assert.AreEqual(turn + 4, hero.Turn);
            Assert.AreSame(cure, hero.FindItem("Potion_Curing"));
            Assert.AreEqual(-1, hero.CurrentField.Items.IndexOf(cure));
        }

        private static void CheckCureResult(NWGameSpace game, BSLib.ExtPoint start, int turn, bool transformed, bool blessed)
        {
            var hero = game.Player;
            FieldPlay.RequireSurvival(hero, turn);
            FieldPlay.RequireControl(game);
            Assert.AreEqual(turn, hero.Turn);
            Assert.AreEqual(start, hero.Location);
            Assert.AreEqual(37, hero.Experience);
            Assert.AreEqual(GlobalVars.cid_Viking, hero.CLSID);
            Assert.IsFalse(hero.Prowling);
            Assert.AreEqual(!blessed, hero.Effects.FindEffectByID(EffectID.eid_Lycanthropy) != null);
            Assert.IsNull(hero.FindItem("Potion_Curing"));
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Vial"));
            Assert.AreEqual(transformed ? 1 : 6, hero.Items.Count);
            Assert.AreEqual(transformed ? null : "Mace", hero.PrimaryWeapon?.Entry.Sign);
            foreach (string sign in new[] { "Mace", "LeatherArmor", "Ring_SoulTrapping" }) {
                if (!transformed) Assert.IsTrue(hero.FindItem(sign).InUse, sign);
                int dropped = 0;
                var items = hero.CurrentField.Items;
                for (int i = 0; i < items.Count; i++) {
                    if (items[i].Entry.Sign != sign || !items[i].Location.Equals(start)) continue;
                    Assert.IsFalse(items[i].InUse, sign);
                    dropped += items[i].Count;
                }
                Assert.AreEqual(transformed ? 1 : 0, dropped, sign);
            }
            var quest = QuestValidationTests.RequireQuest(game, GlobalVars.iid_Gungnir);
            Assert.AreEqual(GlobalVars.cid_Odin, quest.DeityID);
            Assert.AreEqual(QuestItemState.None, quest.Stage);
            Assert.IsFalse(quest.IsComplete);
        }

        [Test]
        public void ProwlingExpiresInAnotherField_PreservesOccupantAndSingleRegistration()
        {
            CheckThokkExpiry(false);
        }

        [Test]
        public void SavedWerewolf_ExpiresLikeUninterruptedThokkInAnotherField()
        {
            CheckThokkExpiry(true);
        }

        [Test]
        public void IllusorySelf_RetainsIdentityThroughProwlingAndLegacySnapshotRestore()
        {
            const int slot = SaveLoadScenarios.TestSlot;
            foreach (var source in new[] { EffectID.eid_Insanity, EffectID.eid_Lycanthropy }) {
                using var seed = new SeededEngine(58);
                SaveLoadScenarios.CopyFixtureToSlot(FindRepoRoot(), "slot8", slot);
                using var game = TravelTests.Load();
                var hero = game.Player;
                hero.SetSkill(SkillID.Sk_Spellcasting, 3);
                hero.MPMax = hero.MPCur = 6;
                int before = hero.CurrentField.Creatures.Count;
                hero.UseSpell(EffectID.eid_IllusorySelf, null);
                var copy = hero.CurrentField.Creatures[before];
                Assert.IsTrue(copy.Illusion);
                var where = copy.Location.Clone();
                copy.ProwlingBegin(source);
                Assert.IsTrue(copy.Prowling);
                int form = copy.CLSID;
                var image = copy.ProwlImage;
                game.SaveGame(slot);
                Assert.AreEqual(29, TerrainRevision(slot));
                game.LoadGame(slot);
                hero = game.Player;
                copy = (NWCreature)hero.CurrentField.FindCreature(where.X, where.Y);
                Assert.IsTrue(copy.Prowling);
                Assert.IsTrue(copy.Illusion);
                Assert.AreEqual(form, copy.CLSID);
                CollectionAssert.AreEqual(image, copy.ProwlImage);
                copy.ProwlingEnd();
                Assert.IsFalse(copy.Prowling);
                Assert.AreEqual(hero.CLSID, copy.CLSID);
                Assert.IsTrue(copy.Illusion);
                Assert.IsFalse(hero.Illusion);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        private static int TerrainRevision(int slot)
        {
            using (var reader = new BinaryReader(File.OpenRead(NWGameSpace.GetSaveFile(NWGameSpace.SAVEFILE_TERRAINS, slot)))) {
                var header = new FileHeader();
                header.Read(reader);
                return header.Version.Revision;
            }
        }

        private static void CheckThokkExpiry(bool reload)
        {
            string root = FindRepoRoot();
            const int slot = SaveLoadScenarios.TestSlot;
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
            BSLib.ExtPoint start, landing;
            int count;
            var game = HarnessBootstrap.Init(root);
            try {
                game.LoadGame(slot);
                var thokk = game.FindCreature(GlobalVars.cid_Thokk);
                Assert.IsNotNull(thokk);
                var destination = thokk.CurrentField;
                landing = thokk.Location;
                Assert.AreSame(thokk, TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_Thokk));
                var origin = thokk.CurrentField;
                start = thokk.Location;
                Assert.AreNotSame(origin, destination);

                thokk.ProwlingBegin(EffectID.eid_Lycanthropy);
                Assert.AreEqual(GlobalVars.cid_Werewolf, thokk.CLSID);
                thokk.TransferTo(destination.Layer.EntryID, destination.Coords.X, destination.Coords.Y,
                    landing.X, landing.Y, destination.AreaRect, true, false);
                Assert.IsNull(origin.FindCreature(start.X, start.Y));
                var rat = origin.AddCreature(start.X, start.Y, game.FindDataEntry("Rat").GUID);
                Assert.IsNotNull(rat);
                Assert.AreSame(rat, origin.FindCreature(start.X, start.Y));
                Assert.AreSame(thokk, destination.FindCreature(landing.X, landing.Y));
                count = destination.Creatures.Count;

                thokk.Effects.FindEffectByID(EffectID.eid_Prowling).Duration = 1;
                if (reload) {
                    int layer = destination.Layer.EntryID;
                    var coords = destination.Coords;
                    var image = thokk.ProwlImage;
                    Assert.IsTrue(thokk.Prowling);
                    Assert.IsNotNull(image);
                    game.SaveGame(slot);
                    Assert.AreEqual(23, TerrainRevision(slot));
                    game.Dispose();
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);

                    game = HarnessBootstrap.Init(root);
                    game.LoadGame(slot);
                    origin = game.Player.CurrentField;
                    rat = (NWCreature)origin.FindCreature(start.X, start.Y);
                    Assert.AreEqual("Rat", rat.Entry.Sign);
                    destination = game.GetField(layer, coords.X, coords.Y);
                    thokk = (NWCreature)destination.FindCreature(landing.X, landing.Y);
                    Assert.AreEqual(GlobalVars.cid_Werewolf, thokk.CLSID);
                    Assert.AreEqual(1, thokk.Effects.FindEffectByID(EffectID.eid_Prowling).Duration);
                    Assert.IsTrue(thokk.Prowling);
                    CollectionAssert.AreEqual(image, thokk.ProwlImage);
                }

                thokk.Stamina = 0; // Prevent an AI move after expiry.
                thokk.DoTurn();

                Assert.AreEqual(GlobalVars.cid_Thokk, thokk.CLSID);
                Assert.AreSame(rat, origin.FindCreature(start.X, start.Y));
                Assert.AreSame(destination, thokk.CurrentField);
                Assert.AreEqual(landing, thokk.Location);
                Assert.AreSame(thokk, destination.FindCreature(landing.X, landing.Y));
                Assert.AreEqual(count, destination.Creatures.Count);
                Assert.GreaterOrEqual(destination.Creatures.IndexOf(thokk), 0);
                Assert.AreEqual(-1, origin.Creatures.IndexOf(thokk));
                Assert.IsFalse(thokk.Prowling);
                Assert.IsNull(thokk.ProwlImage);
                Assert.IsNull(thokk.Effects.FindEffectByID(EffectID.eid_Prowling));
                game.SaveGame(slot);
                Assert.AreEqual(21, TerrainRevision(slot));
            } finally {
                game.Dispose();
            }
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            using (var restored = HarnessBootstrap.Init(root)) {
                restored.LoadGame(slot);
                var rat = (NWCreature)restored.Player.CurrentField.FindCreature(start.X, start.Y);
                Assert.IsNotNull(rat);
                Assert.AreEqual("Rat", rat.Entry.Sign);
                var thokk = restored.FindCreature(GlobalVars.cid_Thokk);
                Assert.IsNotNull(thokk);
                Assert.AreSame(thokk, thokk.CurrentField.FindCreature(landing.X, landing.Y));
                Assert.AreEqual(count, thokk.CurrentField.Creatures.Count);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void SavedInsanity_UsesTemporaryBrainAndPreservesWorldEvents()
        {
            CheckGuardEffect(EffectID.eid_Insanity, InvokeMode.im_ItSelf);
        }

        [Test]
        public void DirectProwlingEffect_RestoresGuardsmanAfterReload()
        {
            CheckGuardEffect(EffectID.eid_Prowling, InvokeMode.im_Use);
        }

        private static void CheckGuardEffect(EffectID effect, InvokeMode mode)
        {
            string root = FindRepoRoot();
            const int slot = SaveLoadScenarios.TestSlot;
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
            BSLib.ExtPoint tile;
            using (var game = HarnessBootstrap.Init(root)) {
                game.LoadGame(slot);
                var guard = TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_Guardsman);
                Assert.IsInstanceOf<WarriorBrain>(guard.Brain);
                tile = guard.Location;
                guard.UseEffect(effect, null, mode, null);
                Assert.IsTrue(guard.Prowling);
                Assert.IsInstanceOf<BeastBrain>(guard.Brain);
                guard.Effects.FindEffectByID(EffectID.eid_Prowling).Duration = 1;
                game.IsRagnarok = true;
                game.BifrostCollapsed = true;
                game.SaveGame(slot);
            }
            using (var game = HarnessBootstrap.Init(root)) {
                game.LoadGame(slot);
                Assert.IsTrue(game.IsRagnarok);
                Assert.IsTrue(game.BifrostCollapsed);
                var guard = (NWCreature)game.Player.CurrentField.FindCreature(tile.X, tile.Y);
                Assert.AreEqual(GlobalVars.cid_Guardsman, guard.CLSID);
                Assert.IsTrue(guard.Prowling);
                Assert.IsInstanceOf<BeastBrain>(guard.Brain);
                guard.Stamina = 0;
                guard.DoTurn();
                Assert.IsFalse(guard.Prowling);
                Assert.IsInstanceOf<WarriorBrain>(guard.Brain);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void MissingNpcImage_DoesNotTruncateExistingSlot()
        {
            string root = FindRepoRoot();
            const int slot = SaveLoadScenarios.TestSlot;
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
            using (var game = HarnessBootstrap.Init(root)) {
                game.LoadGame(slot);
                var thokk = game.FindCreature(GlobalVars.cid_Thokk);
                thokk.ProwlingBegin(EffectID.eid_Lycanthropy);
                thokk.ProwlImage = null;
                Assert.Throws<InvalidDataException>(() => game.SaveGame(slot));
                AssertFixtureUnchanged(root);
            }
        }

        [Test]
        public void PlayerProwlingExpiresAtCrossroads_KeepsSingleRegistrationAndPressedDisk()
        {
            string root = FindRepoRoot();
            const int slot = SaveLoadScenarios.TestSlot;
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
            using (var game = HarnessBootstrap.Init(root)) {
                game.LoadGame(slot);
                var player = game.Player;
                var origin = player.CurrentField;
                player.ProwlingBegin(EffectID.eid_Insanity);
                Assert.IsTrue(player.Prowling);
                player.TransferTo(GlobalVars.Layer_Crossroads, 0, 0, 38, 9, StaticData.MapArea, true, false);
                var field = player.CurrentField;
                Assert.AreEqual(GlobalVars.Land_Crossroads, field.LandID);
                Assert.AreEqual(PlaceID.pid_cr_Disk_Pressed, field.GetTile(38, 9).ForeBase);
                Assert.AreSame(player, field.FindCreature(38, 9));
                int count = field.Creatures.Count;

                player.Effects.FindEffectByID(EffectID.eid_Prowling).Duration = 1;
                player.DoTurn();

                Assert.IsFalse(player.Prowling);
                Assert.IsNotNull(player.Memory.Find("Land_Crossroads"));
                Assert.IsTrue(field.Visited);
                Assert.AreSame(field, player.CurrentField);
                Assert.AreSame(player, field.FindCreature(38, 9));
                Assert.AreEqual(PlaceID.pid_cr_Disk_Pressed, field.GetTile(38, 9).ForeBase);
                Assert.AreEqual(count, field.Creatures.Count);
                Assert.GreaterOrEqual(field.Creatures.IndexOf(player), 0);
                Assert.AreEqual(-1, origin.Creatures.IndexOf(player));
            }
        }

        [Test]
        public void ReloadOverlappingEffectsContinuesForcedTurnsUntilWakeup()
        {
            string root = FindRepoRoot();
            NWGameSpace game = HarnessBootstrap.Init(root);
            const int slot = SaveLoadScenarios.TestSlot;
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
            game.LoadGame(slot);
            game.Player.AddEffect(EffectID.eid_Sleep, ItemState.is_Normal,
                EffectAction.ea_Persistent, 2, "");
            game.Player.AddEffect(EffectID.eid_Paralysis, ItemState.is_Normal,
                EffectAction.ea_Persistent, 1, "");
            game.TurnState = TurnState.Skip;
            game.SaveGame(slot);
            game.Dispose();
            game = HarnessBootstrap.Init(root);
            game.LoadGame(slot);
            Assert.IsFalse(game.Player.HasTurn());
            Assert.AreEqual(TurnState.Skip, game.TurnState);
            int turn = game.Player.Turn;
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, game.Player.Turn);
            Assert.IsNull(game.Player.Effects.FindEffectByID(EffectID.eid_Paralysis));
            Assert.IsFalse(game.Player.HasTurn());
            Assert.AreEqual(TurnState.Skip, game.TurnState);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 2, game.Player.Turn);
            Assert.IsTrue(game.Player.HasTurn());
            Assert.AreNotEqual(TurnState.Skip, game.TurnState);
        }

        [Test]
        public void ReloadDuringProwlingRestoresPlayerControl()
        {
            string root = FindRepoRoot();
            NWGameSpace game = HarnessBootstrap.Init(root);
            const int slot = SaveLoadScenarios.TestSlot;
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
            game.LoadGame(slot);
            var player = game.Player;
            var saved = PlayerSnapshot.Capture(player);
            int turn = player.Turn;
            player.ProwlingBegin(EffectID.eid_Lycanthropy);
            Assert.IsTrue(player.Prowling);
            Assert.AreEqual(TurnState.Skip, game.TurnState);
            player.RequestProwlingEnd();
            game.LoadGame(slot);
            Assert.IsFalse(player.Prowling);
            Assert.IsNull(player.ProwlImage);
            Assert.AreEqual(TurnState.Wait, game.TurnState);
            saved.AssertMatches(PlayerSnapshot.Capture(player), "reload during prowling");
            TestWorld.RunTurns(game, 1);
            Assert.AreEqual(turn + 1, player.Turn);
            Assert.IsFalse(File.ReadAllText(HarnessBootstrap.LogPath).Contains("ProwlImage is null"));
        }

        [Test]
        public void ProwlingSaveDoesNotTruncateExistingSlot()
        {
            string root = FindRepoRoot();
            NWGameSpace game = HarnessBootstrap.Init(root);
            const int slot = SaveLoadScenarios.TestSlot;
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", slot);
            game.LoadGame(slot);
            game.Player.ProwlingBegin(EffectID.eid_Insanity);
            Assert.AreEqual("Wait until you regain control before saving.", NWGameSpace.ProwlingSaveMessage);
            var locale = new Locale();
            var host = (TestHost)GlobalVars.nwrHost;
            try {
                Assert.IsTrue(locale.SetLang("Русский"));
                host.LangExt = "ru";
                StringAssert.Contains("сохран", NWGameSpace.ProwlingSaveMessage);
                Assert.Throws<System.InvalidOperationException>(() => game.SaveGame(slot));
            } finally {
                host.LangExt = "en";
                Assert.IsTrue(locale.SetLang("English"));
            }
            AssertFixtureUnchanged(root);
        }

        private static void AssertFixtureUnchanged(string root)
        {
            foreach (string ext in new[] { "rgp", "rgt", "rgj" }) {
                string name = "rgame_8." + ext;
                CollectionAssert.AreEqual(File.ReadAllBytes(Path.Combine(SaveLoadScenarios.FixtureDir(root, "slot8"), name)),
                    File.ReadAllBytes(Path.Combine(root, "save", name)));
            }
        }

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

        [Test]
        public void ProwlingEnd_NullImage_DoesNotThrow()
        {
            NWGameSpace game = TestBootstrap.EnsureGame(null);
            var cr = new NWCreature(game, null);
            cr.InitEx(GlobalVars.cid_Viking, true, false);
            cr.Prowling = true;
            cr.ProwlImage = null;
            cr.ProwlingEnd();
            Assert.IsFalse(cr.Prowling);
        }

        [Test]
        public void ProwlingLastTick_DoesNotThrowDuringEffectsExecute()
        {
            string repoRoot = FindRepoRoot();
            NWGameSpace game = HarnessBootstrap.Init(repoRoot);
            SaveLoadScenarios.CopyFixtureToSlot(repoRoot, "slot8", SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);

            Player player = game.Player;
            player.ProwlingBegin(EffectID.eid_Insanity);
            Assert.IsTrue(player.Prowling);
            Assert.IsNotNull(player.ProwlImage);

            Effect prowling = player.Effects.FindEffectByID(EffectID.eid_Prowling);
            Assert.IsNotNull(prowling);
            prowling.Duration = 1;

            Assert.DoesNotThrow(() => player.DoTurn());
            Assert.IsFalse(player.Prowling);
        }
    }
}
