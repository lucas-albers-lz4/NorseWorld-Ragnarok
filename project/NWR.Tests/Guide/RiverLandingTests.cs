using System;
using BSLib;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class RiverLandingTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

        [Test]
        public void SameBlueExit_StrandedAndConnectedBanksCanBothSpendPaidRecall()
        {
            CompareBanks(null);
        }

        internal static void CompareBanks(string result)
        {
            using var seed = new SeededEngine(71);
            using (var game = HarnessBootstrap.Init(Root)) {
                if (result == null) WastelandAccessTests.BuyTravelKit(game);
                else WastelandAccessTests.ReplayKit(game);
                using var departure = new SeededEngine(69);
                QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, game.Player.FindItem("Scroll_Traveling").UID);
                Assert.AreEqual(GlobalVars.Land_Crossroads, game.Player.CurrentField.LandID);
                game.SaveGame(Slot);
            }

            // Same generated map, route and purchases. Only the disk rolls change.
            int delayed = ReturnFromRiver(6, true, result);
            int immediate = ReturnFromRiver(71, false, result);
            Assert.AreEqual(result == null ? 47 : 43, immediate - delayed, "Satiety spent pursuing the herb");
            using var reload = HarnessBootstrap.Init(Root);
            reload.LoadGame(Slot);
            CheckVillage(reload.Player, 123);
            Assert.AreEqual(immediate, reload.Player.Satiety);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static int ReturnFromRiver(int roll, bool connected, string result)
        {
            using var game = HarnessBootstrap.Init(Root);
            ((TestHost)GlobalVars.nwrHost).ForwardQueuedEvents = result != null;
            game.LoadGame(Slot);
            var hero = game.Player;
            using var trip = new SeededEngine(roll);
            FieldPlay.CrossDisks(game, FieldPlay.Order, t => t == PlaceID.pid_cr_b || t == PlaceID.pid_cr_ba);
            var river = hero.CurrentField;
            Assert.AreEqual(GlobalVars.Land_VidRiver, river.LandID);
            Assert.AreEqual(new ExtPoint(3, 7), hero.Field);
            Assert.AreEqual(connected ? new ExtPoint(63, 16) : new ExtPoint(14, 17), hero.Location);
            Assert.AreEqual(122, hero.Turn);
            Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, "Scroll_Recall"));

            // Isolate ordinary walking terrain from moving enemies, traps and digging.
            var herb = (Item)river.FindItem(34, 16);
            Assert.AreEqual("StrangeHerb", herb.Entry.Sign);
            var layer = river.Layer;
            const int W = StaticData.FieldWidth, H = StaticData.FieldHeight;
            var goal = river.GetLayerTileCoords(herb.Location);
            int step = FieldPlay.Search(river.GetLayerTileCoords(hero.Location), layer.Width, layer.Height,
                FieldPlay.Order, (x, y) => layer.GetField(x / W, y / H).IsValidMove(x % W, y % H, hero.Movements),
                (x, y) => x == goal.X && y == goal.Y ? 0 : -1, out _);
            Assert.AreEqual(connected, step != Directions.DtNone);
            if (connected) {
                // Even a reachable meal can be lost while approaching the known tile.
                using var walk = new SeededEngine(69);
                OdinRoute.Walk(hero, goal);
                Assert.AreEqual("Bandit", ((NWCreature)herb.Owner).Entry.Sign);
                Assert.IsNull(hero.FindItem("StrangeHerb"));
            }

            QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, hero.FindItem("Scroll_Recall").UID);
            int turn = connected ? (result == null ? 170 : 166) : 123;
            CheckVillage(hero, turn);
            if (result != null) {
                game.SaveGame(10);
                game.LoadGame(10);
                hero = game.Player;
                CheckVillage(hero, turn);
                System.IO.File.WriteAllText(result + "." + roll, TravelKitReplay.Result(hero));
            }
            if (!connected) game.SaveGame(Slot);
            Console.WriteLine($"Vid River roll {roll}: home on turn {hero.Turn}, satiety {hero.Satiety}");
            return hero.Satiety;
        }

        private static void CheckVillage(Player hero, int turn)
        {
            Assert.AreEqual(turn, hero.Turn);
            Assert.AreEqual(CreatureState.Alive, hero.State);
            Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
            Assert.AreSame(hero, hero.CurrentField.FindCreature(hero.PosX, hero.PosY));
            Assert.AreEqual(62, hero.Money);
            Assert.IsNull(hero.FindItem("Scroll_Recall"));
            Assert.IsNull(hero.FindItem("Scroll_Traveling"));
            Assert.IsNull(hero.FindItem("Scroll_Blessing"));
        }
    }
}
