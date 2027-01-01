using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;
using ZRLib.Grammar;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class DecayMealTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        [Test]
        public void ShadeAndSlinn_ZeroNutritionOnFreshAndLastEdibleTurns()
        {
            Check("Shade", 0, RS.rs_YouGnawOnBones);
            Check("Slinn", 0, RS.rs_MeatRots);
        }

        [Test]
        public void PredenAndRetchweed_NegativeNutritionAndGaggingAfterPickup()
        {
            Check("Preden", -30, RS.rs_Ughh);
            Check("Retchweed", -1, RS.rs_YouRetch);
        }

        private static void Check(string sign, int food, short message)
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            using var game = TravelTests.Load();
            var field = DisruptionHornTests.Chamber(game);
            var hero = game.Player;
            // Ensure a real kill, including the Shade's magical weapon requirement.
            VillageShop.Equip(game, hero.PrimaryWeapon, false);
            var staff = TestWorld.SpawnItem(hero, "IvoryStaff", 1, true);
            staff.State = ItemState.is_Normal;
            VillageShop.Equip(game, staff, true);
            hero.ToHit = 250;
            var foe = field.AddCreature(8, 8, game.FindDataEntry(sign).GUID);
            foe.HPCur = 1;
            Act(game, CreatureAction.caAttackMelee, Directions.DtNorth);
            var body = (Item)field.Items.FindByCLSID(GlobalVars.iid_DeadBody);
            Assert.IsNotNull(body, sign);
            Assert.AreSame(foe, body.Contents[0]);
            Assert.AreEqual(CreatureState.Dead, foe.State);
            Assert.AreEqual(food, body.Satiety);
            Act(game, CreatureAction.caMove, Directions.DtNorth);
            Assert.AreEqual(hero.Location, body.Location);
            Act(game, CreatureAction.caItemPickup, body.UID);
            Assert.AreSame(body, hero.FindItem("DeadBody"));
            int left = -foe.Turn;
            Assert.That(left, Is.InRange(5, 20)); // Still fresh on pickup.
            Console.WriteLine($"{sign}: {left} ticks left on pickup, nutrition {food}");
            game.SaveGame(Slot);
            Eat();
            game.LoadGame(Slot);
            hero = game.Player;
            for (int i = left; i > 1; i--) {
                Assert.AreEqual(-i, ((NWCreature)hero.FindItem("DeadBody").Contents[0]).Turn);
                Act(game, CreatureAction.caWait, 0);
            }
            Assert.AreEqual(-1, ((NWCreature)hero.FindItem("DeadBody").Contents[0]).Turn);
            game.SaveGame(Slot);
            Eat();
            game.LoadGame(Slot);
            hero = game.Player;
            Assert.AreEqual(-1, ((NWCreature)hero.FindItem("DeadBody").Contents[0]).Turn);
            int before = hero.Satiety;
            Act(game, CreatureAction.caWait, 0);
            Assert.IsNull(hero.FindItem("DeadBody"));
            Assert.AreEqual(before - 1, hero.Satiety);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);

            void Eat()
            {
                var meal = hero.FindItem("DeadBody");
                var corpse = (NWCreature)meal.Contents[0];
                Assert.AreEqual(sign, corpse.Entry.Sign);
                string expected = message == RS.rs_YouGnawOnBones
                    ? BaseLocale.Format(message, new object[] { corpse.GetDeclinableName(Number.nSingle, Case.cGenitive) })
                    : BaseLocale.GetStr(message);
                var messages = ((TestHost)GlobalVars.nwrHost).Messages;
                messages.Clear();
                int satiety = hero.Satiety;
                bool old = corpse.Turn > -5;
                Act(game, CreatureAction.caItemUse, meal.UID);
                CollectionAssert.Contains(messages, expected);
                Assert.AreEqual(old, messages.Contains(BaseLocale.GetStr(RS.rs_MeatWasOld)));
                Assert.AreEqual(satiety + food - 1, hero.Satiety);
                Assert.IsNull(hero.FindItem("DeadBody"));
                Assert.IsNull(hero.CurrentField.Items.FindByCLSID(GlobalVars.iid_DeadBody));
            }
        }
    }
}
