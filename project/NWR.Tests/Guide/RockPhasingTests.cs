using System;
using BSLib;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    // FOOD-09, guide pp. 39–41 and 63. Compare a potion expiring inside
    // ordinary rock with the separate phase-hole restraint in FOOD-07.
    [TestFixture]
    public class RockPhasingTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

        private static Item Supply(Player hero, string sign)
        {
            var item = TestWorld.SpawnItem(hero, sign, 1, true);
            Assert.IsNotNull(item, sign);
            item.State = ItemState.is_Normal;
            return item;
        }

        private static void Drink(NWGameSpace game)
        {
            var hero = game.Player;
            var potion = Supply(hero, "Potion_Phasing");
            QuestAcquisitionTests.Act(game, CreatureAction.caItemUse, potion.UID);
            Assert.IsNull(hero.FindItem("Potion_Phasing"));
            Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Phase));
        }

        private static ExtPoint ExpireInRock(NWGameSpace game, bool enclosed)
        {
            var hero = game.Player;
            var field = game.GetField(GlobalVars.Layer_Svartalfheim3, 1, 2);
            field.Creatures.Clear();
            field.FillBackground(PlaceID.pid_Floor);
            field.FillForeground(PlaceID.pid_Undefined);
            for (int y = 9; y <= 11; y++)
                for (int x = 11; x <= 13; x++)
                    field.GetTile(x, y).Background = PlaceID.pid_Rock;
            hero.TransferTo(field.Layer.EntryID, 1, 2, 10, 10, StaticData.MapArea, true, false);
            Assert.IsFalse(hero.CanMove(field, 11, 10));
            Drink(game);
            var origin = new ExtPoint(enclosed ? 12 : 11, 10);
            for (int x = 11; x <= origin.X; x++) {
                Assert.IsTrue(hero.CanMove(field, x, 10));
                QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtEast);
                Assert.AreSame(hero, field.FindCreature(x, 10));
            }
            int remaining = hero.Effects.FindEffectByID(EffectID.eid_Phase).Duration;
            Assert.That(remaining, Is.InRange(1, 35));
            for (int i = 0; i < remaining; i++)
                QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
            Assert.AreEqual(origin, hero.Location);
            Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Phase));
            Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_PhaseTrap));
            Assert.IsFalse(hero.CanMove(field, origin.X, origin.Y));
            Assert.AreEqual(!enclosed, hero.CanMove(field, origin.X - 1, origin.Y));
            return origin;
        }

        private static void CheckExit(NWGameSpace game, string sign, ExtPoint landing, bool blocked)
        {
            var hero = game.Player;
            var field = hero.CurrentField;
            Assert.AreEqual(landing, hero.Location);
            Assert.AreSame(hero, field.FindCreature(landing.X, landing.Y));
            Assert.IsFalse(hero.FindItem(sign).InUse);
            Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Relocation));
            Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Phase));
            Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_PhaseTrap));
            Assert.AreEqual(PlaceID.pid_Rock, field.GetTile(11, 10).BackBase);
            Assert.AreEqual(!blocked, hero.CanMove(field, landing.X - 1, landing.Y));
            if (blocked) {
                QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtWest);
                Assert.AreEqual(landing, hero.Location);
                Drink(game);
                Assert.IsTrue(hero.CanMove(field, landing.X - 1, landing.Y));
            }
            QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtWest);
            Assert.AreSame(hero, field.FindCreature(landing.X - 1, landing.Y));
            Assert.IsNull(field.FindCreature(landing.X, landing.Y));
            if (blocked) {
                QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtWest);
                Assert.AreSame(hero, field.FindCreature(10, 10));
            }
            Assert.AreEqual(PlaceID.pid_Floor, field.GetTile(hero.PosX, hero.PosY).BackBase);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void ExpiredPhasing_CompareRelocationAndDelusionAtRockEdgeAndCenterAfterRemovalAndReload()
        {
            foreach (bool enclosed in new[] { false, true })
            foreach (string sign in new[] { "Ring_Delusion", "Ring_Relocation" })
            using (new SeededEngine(39)) {
                bool relocates = sign == "Ring_Relocation";
                bool blocked = enclosed && !relocates;
                int turn;
                ExtPoint landing;
                SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
                using (var game = HarnessBootstrap.Init(Root)) {
                    game.LoadGame(Slot);
                    var origin = ExpireInRock(game, enclosed);
                    var hero = game.Player;
                    var field = hero.CurrentField;
                    var ring = Supply(hero, sign);
                    int before = hero.Turn;
                    using (new SeededEngine(39)) {
                        QuestAcquisitionTests.Act(game, CreatureAction.caItemWear, ring.UID);
                        Assert.IsTrue(ring.InUse);
                        for (int i = 0; i < 40 && hero.Location.Equals(origin); i++)
                            QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
                    }
                    landing = hero.Location;
                    Console.WriteLine("{0} from {1} to {2} in {3} turns including wear", sign, origin, landing, hero.Turn - before);
                    Assert.AreEqual(relocates, !landing.Equals(origin));
                    if (relocates) {
                        Assert.IsNull(field.FindCreature(origin.X, origin.Y));
                        Assert.AreSame(ring, hero.Effects.FindEffectByID(EffectID.eid_Relocation).Source);
                        Assert.AreEqual(PlaceID.pid_Floor, field.GetTile(landing.X, landing.Y).BackBase);
                    }
                    QuestAcquisitionTests.Act(game, CreatureAction.caItemRemove, ring.UID);
                    turn = hero.Turn;
                    game.SaveGame(Slot);
                    CheckExit(game, sign, landing, blocked);
                }
                using (var game = HarnessBootstrap.Init(Root)) {
                    game.LoadGame(Slot);
                    Assert.AreEqual(turn, game.Player.Turn);
                    CheckExit(game, sign, landing, blocked);
                }
            }
        }
    }
}
