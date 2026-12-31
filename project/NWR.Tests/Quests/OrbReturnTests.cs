using System;
using BSLib;
using NUnit.Framework;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Quests
{
    [TestFixture]
    public class OrbReturnTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        private static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            var game = TravelTests.Load();
            var hero = game.Player;
            hero.SetRecallPos(); // Keep the village for Recall, separate from the Temple.
            var temple = game.GetField(GlobalVars.Layer_Svartalfheim3, 1, 2);
            var prison = game.GetField(GlobalVars.Layer_Vanaheim, 0, 0);
            foreach (var field in new[] { temple, prison }) {
                TestWorld.ClearCreatures(field);
                field.FillBackground(PlaceID.pid_Floor);
                field.FillForeground(PlaceID.pid_Undefined);
            }
            hero.TransferTo(GlobalVars.Layer_Svartalfheim3, 1, 2, 10, 10, StaticData.MapArea, true, false);
            hero.Morality = 75;
            // Start at the successful transfer. OrbDeliveryTests exercises the item and targeting.
            hero.EnterOrbPrison(5, 5);
            Assert.AreSame(prison, hero.CurrentField);
            Assert.AreEqual(new ExtPoint(5, 5), hero.Location);
            return game;
        }

        private static void Wait(NWGameSpace game)
        {
            int turn = game.Player.Turn;
            game.DoPlayerAction(CreatureAction.caWait, 0);
            game.ProcessGameStep(delayForcedTurn: false);
            Assert.AreEqual(turn + 1, game.Player.Turn);
            Assert.AreEqual(CreatureState.Alive, game.Player.State);
            Assert.AreSame(game.Player, game.Player.CurrentField.FindCreature(game.Player.PosX, game.Player.PosY));
            Assert.AreEqual(75, game.Player.Morality);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void VoluntaryEntry_RejectsHazardsBeforeUsingTheOnlySafeCorner()
        {
            using var seed = new SeededEngine(75);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            using var game = TravelTests.Load();
            var hero = game.Player;
            var village = hero.CurrentField;
            var prison = game.GetField(GlobalVars.Layer_Vanaheim, 0, 0);
            TestWorld.ClearCreatures(prison);
            prison.FillBackground(PlaceID.pid_Space);
            prison.FillForeground(PlaceID.pid_Undefined);
            prison.GetTile(3, 3).Background = PlaceID.pid_Floor;
            prison.GetTile(3, 3).Foreground = PlaceID.pid_PoisonSpikeTrap;
            prison.GetTile(20, 10).Background = PlaceID.pid_Floor;
            prison.AddCreature(20, 10, game.FindDataEntry("Rat").GUID);
            var orb = TestWorld.SpawnItem(hero, "ImprisoningOrb", 1, true);
            orb.State = ItemState.is_Normal;
            void Enter()
            {
                game.DoPlayerAction(CreatureAction.caItemUse, orb.UID);
                ((TestHost)GlobalVars.nwrHost).AnswerCreatureTarget(hero);
                game.ProcessGameStep(delayForcedTurn: false);
                Assert.AreEqual(CreatureState.Alive, hero.State);
                Assert.AreSame(orb, hero.FindItem("ImprisoningOrb"));
            }
            Enter();
            Assert.AreSame(village, hero.CurrentField);
            Assert.IsNull(hero.Memory.Find("OrbDeparture"));
            prison.GetTile(0, 0).Background = PlaceID.pid_Floor;
            Enter();
            Assert.AreSame(prison, hero.CurrentField);
            Assert.AreEqual(new ExtPoint(0, 0), hero.Location);
            Assert.AreSame(hero, prison.FindCreature(0, 0));
            Assert.IsNotNull(hero.Memory.Find("OrbDeparture"));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void FriendlyPrisoner_RemainsAliveAfterReturnAndRecallStillWorks()
        {
            using (new SeededEngine(75))
            using (var game = Start()) {
                var hero = game.Player;
                int dwarf = game.FindDataEntry("Dwarf").GUID;
                var friendly = hero.CurrentField.AddCreature(20, 10, dwarf);
                Assert.IsFalse(friendly.IsEnemy(hero));
                hero.EnterOrbPrison(7, 7); // A second use inside cannot replace the departure.
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                hero = game.Player;
                var prison = hero.CurrentField;
                Wait(game);
                Assert.AreEqual(GlobalVars.Layer_Svartalfheim3, hero.LayerID);
                Assert.AreEqual(new ExtPoint(1, 2), hero.Field);
                Assert.AreEqual(new ExtPoint(10, 10), hero.Location);
                Assert.AreEqual(1, prison.Creatures.Count);
                Assert.AreEqual(dwarf, prison.Creatures[0].CLSID);
                Assert.AreEqual(CreatureState.Alive, prison.Creatures[0].State);
                Assert.IsNull(hero.Memory.Find("OrbDeparture"));
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                Recall(game);
            }
        }

        private static void Recall(NWGameSpace game)
        {
            var hero = game.Player;
            var scroll = TestWorld.SpawnItem(hero, "Scroll_Recall", 1, true);
            scroll.State = ItemState.is_Normal;
            QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, scroll.UID);
            Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
            Assert.AreEqual(new ExtPoint(33, 11), hero.Location);
            Assert.IsNull(hero.Memory.Find("OrbDeparture"));
            Assert.IsNull(hero.FindItem("Scroll_Recall"));
            Assert.AreEqual(75, hero.Morality);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void RecallWithHostileStillAlive_ClearsDepartureAcrossReload()
        {
            using (new SeededEngine(75))
            using (var game = Start()) {
                var prison = game.Player.CurrentField;
                var rat = prison.AddCreature(20, 10, game.FindDataEntry("Rat").GUID);
                Assert.IsTrue(rat.IsEnemy(game.Player));
                Wait(game);
                Assert.AreSame(prison, game.Player.CurrentField);
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                Recall(game);
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                Assert.IsNull(game.Player.Memory.Find("OrbDeparture"));
                Assert.AreEqual(GlobalVars.Land_Village, game.Player.CurrentField.LandID);
            }
        }

        [Test]
        public void OccupiedDeparture_AvoidsTrapsAndPrefersNearestSafeTile()
        {
            using (new SeededEngine(75))
            using (var game = Start()) {
                var temple = game.GetField(GlobalVars.Layer_Svartalfheim3, 1, 2);
                temple.FillBackground(PlaceID.pid_Space);
                temple.GetTile(10, 10).Background = PlaceID.pid_Floor;
                var blocker = temple.AddCreature(10, 10, game.FindDataEntry("Dwarf").GUID);
                temple.GetTile(10, 9).Background = PlaceID.pid_Floor;
                temple.GetTile(10, 9).Foreground = PlaceID.pid_PoisonSpikeTrap;
                Assert.IsTrue(temple.IsTrap(10, 9));
                temple.GetTile(12, 10).Background = PlaceID.pid_Floor;
                temple.GetTile(0, 0).Background = PlaceID.pid_Floor;
                Wait(game);
                Assert.AreSame(temple, game.Player.CurrentField);
                Assert.AreEqual(new ExtPoint(12, 10), game.Player.Location);
                Assert.AreSame(blocker, temple.FindCreature(10, 10));
                Assert.IsNull(game.Player.Memory.Find("OrbDeparture"));
            }
        }

        [Test]
        public void NoSafeLanding_RetriesUntilVillageCornerOpens()
        {
            using (new SeededEngine(75))
            using (var game = Start()) {
                var prison = game.Player.CurrentField;
                var temple = game.GetField(GlobalVars.Layer_Svartalfheim3, 1, 2);
                var village = game.GetField(GlobalVars.Layer_Midgard, 2, 2);
                temple.FillBackground(PlaceID.pid_Space);
                village.FillBackground(PlaceID.pid_Space);
                var messages = ((TestHost)GlobalVars.nwrHost).Messages;
                string released = BaseLocale.GetStr(RS.rs_VanaheimIsEmpty);
                Wait(game);
                Assert.AreSame(prison, game.Player.CurrentField);
                Assert.IsNotNull(game.Player.Memory.Find("OrbDeparture"));
                CollectionAssert.DoesNotContain(messages, released);
                village.GetTile(0, 0).Background = PlaceID.pid_Floor;
                village.GetTile(0, 0).Foreground = PlaceID.pid_Undefined;
                Wait(game);
                Assert.AreSame(village, game.Player.CurrentField);
                Assert.AreEqual(new ExtPoint(0, 0), game.Player.Location);
                Assert.IsNull(game.Player.Memory.Find("OrbDeparture"));
                Assert.AreEqual(1, messages.FindAll(m => m == released).Count);
            }
        }
    }
}
