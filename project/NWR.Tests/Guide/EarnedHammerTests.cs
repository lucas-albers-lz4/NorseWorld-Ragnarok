using System;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Universe;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class EarnedHammerTests
    {
        private const string Eye = "Amulet_SertrudEye";
        private const string Travel = "Scroll_Traveling";
        private const string Stop = "Scroll_TimeStop";
        private const string Blessing = "Scroll_Blessing";

        [Test]
        public void Viking_DeliversMjollnirWithoutWishesAfterFivePaidEyes()
        {
            EyeAcquisitionTests.PurchaseEyes(useVillage: false, transport: true, onward: Deliver);
        }

        private static void VisitAsgard(NWGameSpace game)
        {
            // Select the same confused destination as the first journey, but
            // wait out the mead now that the starting cure has been spent.
            ThokkRouteTests.TravelConfused(game, 393, GlobalVars.Layer_Asgard);
            int start = game.Player.Turn;
            while (game.Player.Confused) {
                Assert.Less(game.Player.Turn - start, 40);
                Act(game, CreatureAction.caWait, 0);
            }
        }

        private static void Deliver(NWGameSpace game)
        {
            var hero = game.Player;
            void Buy(string sign, int limit)
            {
                VillageShop.Pay(hero, VillageShop.FindSupply(game, sign, limit));
                // Match the inventory and touch clients. VillageShop.Pay verifies
                // zero debt, but the clients also reopen intact exits immediately.
                hero.CurrentField.FindBuilding(hero.PosX, hero.PosY).SwitchDoors(DoorState.Opened);
            }

            using var route = new SeededEngine(69);
            using (new SeededEngine(2)) Buy("Potion_Mead", 600);
            using (new SeededEngine(35)) Buy(Travel, 650);
            Assert.AreEqual(1804, hero.Money);
            VisitAsgard(game);
            WalkTo(hero, 40, 11, 90);
            Act(game, CreatureAction.caMove, Directions.DtZenith);
            Assert.AreEqual(GlobalVars.Layer_GodsFortress, hero.LayerID);
            using var halls = new SeededEngine(69);
            TakeSupplies(game);
            using (new SeededEngine(43)) Use(game, Travel);
            FieldPlay.CrossToHalls(game);
            RecoverHammer(game);
            hero = game.Player;
            var hammer = hero.FindItem("Mjollnir");
            Assert.IsNotNull(hammer);
            Assert.AreEqual(QuestItemState.Founded, game.CheckQuestItem(GlobalVars.iid_Mjollnir, GlobalVars.cid_Thor));
            Console.WriteLine($"Recovered Mjollnir on turn {hero.Turn}");

            using var home = new SeededEngine(69);
            using (new SeededEngine(1)) Use(game, "Scroll_Recall");
            Assert.AreEqual(GlobalVars.Land_Village, hero.CurrentField.LandID);
            using (new SeededEngine(2)) Buy("Potion_Mead", 425);
            VisitAsgard(game);
            // Thor can accept the hammer while the Viking waits for the mead to wear off.
            var thor = game.FindCreature(GlobalVars.cid_Thor);
            if (hammer.Owner == hero) FieldPlay.Approach(game, thor, 72, () => hammer.Owner == thor);
            if (hammer.Owner == hero) Act(game, CreatureAction.caWait, 0);
            Assert.AreSame(thor, hammer.Owner);
            int turn = hero.Turn;
            game.SaveGame(SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            hero = game.Player;
            FieldPlay.RequireControl(game);
            Assert.AreEqual(turn, hero.Turn);
            Assert.AreEqual(1744, hero.Money);
            Assert.IsTrue(hero.FindItem("Ring_SoulTrapping").InUse);
            Assert.IsNull(hero.FindItem("Wand_Wishing"));
            Assert.IsNull(hero.FindItem("Mjollnir"));
            Assert.IsNull(hero.FindItem(Eye));
            foreach (var sign in new[] { Travel, "Scroll_Recall", "Potion_Mead" })
                Assert.IsNull(hero.FindItem(sign));
            // This path fits in one blessed stop, leaving the reserve pair intact.
            foreach (var sign in new[] { Stop, Blessing }) {
                Assert.AreEqual(1, CountItems(hero, sign));
                Assert.AreEqual(ItemState.is_Normal, hero.FindItem(sign).State);
            }
            Assert.AreEqual(QuestItemState.Completed, game.CheckQuestItem(GlobalVars.iid_Mjollnir, GlobalVars.cid_Thor));
            int delivered = CountItems(game.FindCreature(GlobalVars.cid_Thor), "Mjollnir");
            Assert.AreEqual(1, delivered);
            if (Environment.GetEnvironmentVariable("MIDGARD_HAMMER_RESULT") is string path)
                System.IO.File.WriteAllText(path, $"{delivered} {turn} {hero.Money} {hero.HPCur} {hero.Satiety}");
            Console.WriteLine($"Delivered Mjollnir by turn {turn} with {hero.Money} gold, {hero.HPCur} HP and {hero.Satiety} satiety");
        }

        private static void Use(NWGameSpace game, string sign) =>
            Act(game, CreatureAction.caItemUse, game.Player.FindItem(sign).UID);

        private static void Bless(NWGameSpace game, string sign)
        {
            var target = game.Player.FindItem(sign);
            Assert.AreEqual(ItemState.is_Normal, target.State);
            FieldPlay.UseScrollOn(game, game.Player.FindItem(Blessing), EffectID.eid_Blessing, target);
            Assert.AreEqual(ItemState.is_Blessed, target.State);
        }

        private static void TakeSupplies(NWGameSpace game)
        {
            var hero = game.Player;
            void Take(string sign) => EyeAcquisitionTests.TakeSupply(game, sign);

            // Keep ordinary Traveling separate for the last trip to Asgard.
            Take(Travel);
            Take(Blessing);
            Bless(game, Travel);
            Take(Stop);
            Take(Blessing);
            Bless(game, Stop);
            Take(Stop);
            Take(Blessing);
            Take(Travel);
            Take("Scroll_Recall");
            Assert.AreEqual(2, CountItems(hero, Stop));
            Assert.AreEqual(2, CountItems(hero, Travel));
        }

        private static int StepToPit(Player hero)
        {
            // With time stopped the defenders will not move out of the way.
            // Use the known map to walk around them and even undiscovered traps.
            var field = hero.CurrentField;
            return FieldPlay.Search(hero.Location, StaticData.FieldWidth, StaticData.FieldHeight, FieldPlay.Order,
                (x, y) => field.FindCreature(x, y) == null && !field.IsTrap(x, y) && hero.CanMove(field, x, y),
                (x, y) => field.GetTile(x, y).ForeBase == PlaceID.pid_SmallPit ? 0 : -1, out _);
        }

        private static void RecoverHammer(NWGameSpace game)
        {
            var hero = game.Player;
            Use(game, Stop);
            int start = hero.Turn;
            for (int remaining = 5; remaining > 0; remaining--) {
                int step;
                while ((step = StepToPit(hero)) != Directions.DtPlace) {
                    Assert.AreNotEqual(Directions.DtNone, step, "No clear path at " + hero.Location);
                    Assert.Less(hero.Turn - start, 200);
                    Assert.IsTrue(game.TimeStop);
                    Act(game, CreatureAction.caMove, step);
                }
                Assert.IsTrue(game.TimeStop);
                var field = hero.CurrentField;
                var pit = field.GetTile(hero.PosX, hero.PosY);
                Assert.IsNull(field.Items.FindByCLSID(GlobalVars.iid_Mjollnir));
                Assert.AreEqual(remaining, CountItems(hero, Eye));
                Act(game, CreatureAction.caItemDrop, hero.FindItem(Eye).UID);
                Assert.AreNotEqual(PlaceID.pid_SmallPit, pit.ForeBase);
                Assert.AreEqual(remaining - 1, CountItems(hero, Eye));
                Assert.IsNull(field.Items.FindByCLSID(GlobalVars.iid_Amulet_SertrudEye));
                if (remaining == 4) {
                    game.SaveGame(SaveLoadScenarios.TestSlot);
                    game.LoadGame(SaveLoadScenarios.TestSlot);
                    hero = game.Player;
                    Assert.AreEqual(GlobalVars.Layer_GrynrHalls, hero.LayerID);
                    Assert.AreEqual(3, CountItems(hero, Eye));
                    Assert.IsTrue(game.TimeStop);
                }
            }
            Assert.IsTrue(game.TimeStop);
            var hammer = hero.CurrentField.Items.FindByCLSID(GlobalVars.iid_Mjollnir);
            Assert.IsNotNull(hammer);
            Act(game, CreatureAction.caItemPickup, hammer.UID);
            Assert.AreSame(hammer, hero.FindItem("Mjollnir"));
        }
    }
}
