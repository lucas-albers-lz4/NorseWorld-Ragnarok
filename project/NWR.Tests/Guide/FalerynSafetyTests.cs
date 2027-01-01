using NUnit.Framework;
using NWR.Creatures;
using NWR.Creatures.Brain;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class FalerynSafetyTests
    {
        private const string Wand = "Wand_Restoration";

        private static Item Meal(NWGameSpace game)
        {
            var meal = TestWorld.SpawnItem(game.Player, "DeadBody", 1, true);
            var body = new NWCreature(game, null);
            body.InitEx(game.FindDataEntry("Faleryn").GUID, true, false);
            body.State = CreatureState.Dead;
            body.Turn = -10;
            meal.Contents.Add(body);
            return meal;
        }

        private static NWCreature Guard(Player hero)
        {
            var guard = (NWCreature)hero.CurrentField.FindCreature(34, 11);
            hero.RecruitMercenary(guard, guard, false);
            Assert.IsTrue(guard.Mercenary);
            return guard;
        }

        private static void Refuse(NWGameSpace game, Item item)
        {
            var hero = game.Player;
            int turn = hero.Turn, satiety = hero.Satiety, charges = item.Bonus;
            var owner = item.Owner;
            game.DoPlayerAction(CreatureAction.caItemUse, item.UID);
            Assert.AreEqual(TurnState.Wait, game.TurnState);
            game.ProcessGameStep();
            Assert.AreEqual(turn, hero.Turn);
            Assert.AreEqual(satiety, hero.Satiety);
            Assert.AreSame(owner, item.Owner);
            Assert.AreEqual(charges, item.Bonus);
        }

        [Test]
        public void WaterRefusalKeepsTheMealShipAndPassengerWithoutSpendingATurn()
        {
            using var seed = new SeededEngine(58);
            foreach (bool sail in new[] { true, false }) {
                using var game = DeadlyMealTests.Start();
                var hero = game.Player;
                var meal = Meal(game);
                var tile = hero.CurrentField.GetTile(32, 11);
                tile.Background = PlaceID.pid_Water;
                tile.Foreground = PlaceID.pid_Undefined;
                if (sail) {
                    Guard(hero);
                    TestWorld.SpawnItem(hero, "Skidbladnir", 1, true);
                    TravelTests.LaunchShip(game, Directions.DtWest);
                } else {
                    hero.SetAbility(AbilityID.Ab_Swimming, 1);
                    Act(game, CreatureAction.caMove, Directions.DtWest);
                }
                Assert.AreEqual(!sail, hero.InWater);
                Assert.IsFalse(hero.CanEatBody(meal));
                Refuse(game, meal);
                Assert.AreSame(meal, hero.FindItem("DeadBody"));
                Assert.AreEqual("Viking", hero.Entry.Sign);
                Assert.AreEqual(sail, hero.Sail);
                if (sail) {
                    var ship = hero.FindItem("Skidbladnir");
                    Assert.AreEqual(1, ship.Contents.Count);
                    Assert.AreSame(((LeaderBrain)hero.Brain).Members[1], ship.Contents[0]);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void UnarmedFalerynWalksButCannotUseARemoteOrEmptyGroundWand()
        {
            using var seed = new SeededEngine(58);
            using var game = DeadlyMealTests.Start();
            var hero = game.Player;
            // Leave the floor wands unattended without villagers collecting them.
            var field = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
            field.Creatures.Clear();
            field.FillBackground(PlaceID.pid_Grass);
            field.FillForeground(PlaceID.pid_Undefined);
            hero.TransferTo(GlobalVars.Layer_Midgard, 4, 4, 33, 11, StaticData.MapArea, true, false);
            hero.Strength = 17; // Below the Viking baseline, even an empty pack must be mobile.
            var ready = TestWorld.SpawnItem(hero, Wand, 1, true);
            ready.Bonus = 2;
            Act(game, CreatureAction.caItemDrop, ready.UID);
            var empty = TestWorld.SpawnItem(hero, Wand, 1, true);
            empty.Bonus = 0;
            Act(game, CreatureAction.caItemDrop, empty.UID);
            Act(game, CreatureAction.caItemUse, Meal(game).UID);
            Assert.AreEqual(0, hero.Items.Count);
            Assert.IsFalse(hero.CanRestoreFromGround(empty));
            Refuse(game, empty);
            Assert.IsTrue(hero.CanRestoreFromGround(ready));
            Act(game, CreatureAction.caMove, Directions.DtWest);
            Assert.AreEqual(32, hero.PosX);
            Assert.IsFalse(hero.CanRestoreFromGround(ready));
            Refuse(game, ready);
            Assert.AreEqual("Faleryn", hero.Entry.Sign);
            Act(game, CreatureAction.caMove, Directions.DtEast);
            Assert.IsTrue(hero.CanRestoreFromGround(ready));
            Act(game, CreatureAction.caItemUse, ready.UID);
            Assert.AreEqual("Viking", hero.Entry.Sign);
            Assert.AreEqual(17, hero.Strength);
            Assert.AreEqual(1, ready.Bonus);
            Assert.AreSame(hero.CurrentField, ready.Owner);
            Assert.AreSame(hero.CurrentField, empty.Owner);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void GiantThenFalerynKeepsTheSamePartyAndRestoresTheOriginalViking()
        {
            using var seed = new SeededEngine(58);
            using var game = DeadlyMealTests.Start();
            var hero = game.Player;
            var guard = Guard(hero);
            int max = hero.HPMax;
            var wand = TestWorld.SpawnItem(hero, Wand, 1, true);
            wand.Bonus = 3;
            VillageShop.Equip(game, wand, true);
            var potion = TestWorld.SpawnItem(hero, "Potion_Transformation", 1, true);
            using (new SeededEngine(1)) Act(game, CreatureAction.caItemUse, potion.UID);
            Assert.AreEqual("HillGiant", hero.Entry.Sign);
            Act(game, CreatureAction.caItemUse, Meal(game).UID);
            Assert.AreEqual("Faleryn", hero.Entry.Sign);
            Assert.AreSame(guard, ((LeaderBrain)hero.Brain).Members[1]);
            game.SaveGame(9);
            game.LoadGame(9);
            hero = game.Player;
            Assert.AreEqual("Faleryn", hero.Entry.Sign);
            var party = ((LeaderBrain)hero.Brain).Members;
            Assert.AreEqual(2, party.Count);
            guard = party[1];
            Assert.AreEqual(GlobalVars.cid_Guardsman, guard.CLSID);
            Assert.IsTrue(guard.Mercenary);
            wand = hero.FindItem(Wand);
            Act(game, CreatureAction.caItemUse, wand.UID);
            Assert.AreEqual(2, wand.Bonus);
            Assert.AreEqual("Viking", hero.Entry.Sign);
            Assert.AreEqual(max, hero.HPMax);
            Assert.AreSame(guard, ((LeaderBrain)hero.Brain).Members[1]);
            Assert.AreSame(guard, hero.CurrentField.FindCreature(guard.PosX, guard.PosY));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
