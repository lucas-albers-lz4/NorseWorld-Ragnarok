using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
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
    public class ReanimatedMealTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        [Test]
        public void ReanimatedAnssk_RetainsNutritionAndSixthSenseAfterSecondDeath()
        {
            Check(SkillID.Sk_Animation);
            Check(SkillID.Sk_GolemCreation);
        }

        private static void Check(SkillID skill)
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            using var game = TravelTests.Load();
            var field = DisruptionHornTests.Chamber(game);
            var hero = game.Player;
            bool animate = skill == SkillID.Sk_Animation;
            var lesson = TestWorld.SpawnItem(hero, animate ? "Potion_Animation" : "Scroll_Knowledge", 1, true);
            lesson.State = ItemState.is_Normal;
            Assert.AreEqual(0, hero.GetSkill(skill));
            // The Knowledge roll selects Golem Creation.
            using (new SeededEngine(15)) Act(game, CreatureAction.caItemUse, lesson.UID);
            Assert.AreEqual(1, hero.GetSkill(skill));

            // Permit only the tile south of the body for reanimation.
            for (int x = 5; x <= 11; x++)
                for (int y = 5; y <= 11; y++)
                    if (x != 8 || (y != 8 && y != 9))
                        field.GetTile(x, y).Foreground = PlaceID.pid_DungeonWall;
            hero.ToHit = 250;
            var foe = field.AddCreature(8, 8, game.FindDataEntry("Anssk").GUID);
            var original = Defeat(Directions.DtNorth);
            var host = (TestHost)GlobalVars.nwrHost;
            int turn = hero.Turn;
            game.DoPlayerAction(CreatureAction.caSkillUse, (int)skill);
            Assert.AreEqual(animate ? EffectID.eid_Animation : EffectID.eid_GolemCreation, host.PendingTarget.EffID);
            Assert.IsTrue(host.PendingTarget.Ext.IsRequire(EffectParams.ep_Item));
            host.AnswerItemTarget(original);
            Assert.IsNull(host.PendingTarget);
            if (!animate) CollectionAssert.Contains(host.Messages, BaseLocale.GetStr(RS.rs_GolemUncontrolled));
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn);
            Assert.IsNull(hero.FindItem("DeadBody"));
            Assert.AreSame(foe, field.FindCreature(8, 9));
            Assert.IsNull(field.Items.FindByCLSID(GlobalVars.iid_DeadBody));
            Assert.AreEqual(CreatureState.Alive, foe.State);
            Assert.AreEqual("Anssk", foe.Entry.Sign);

            game.SaveGame(Slot);
            game.LoadGame(Slot);
            hero = game.Player;
            field = hero.CurrentField;
            foe = (NWCreature)field.FindCreature(8, 9);
            Assert.AreEqual("Anssk", foe.Entry.Sign);
            var meal = Defeat(Directions.DtSouth);
            Console.WriteLine($"{skill}: {meal.Name}");
            Assert.AreEqual(0, hero.GetAbility(AbilityID.Ab_SixthSense));
            int food = hero.Satiety;
            Act(game, CreatureAction.caItemUse, meal.UID);
            Assert.AreEqual(food, hero.Satiety); // One point offsets the turn.
            Assert.AreEqual(1, hero.GetAbility(AbilityID.Ab_SixthSense));
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            hero = game.Player;
            Assert.AreEqual(1, hero.GetAbility(AbilityID.Ab_SixthSense));
            Assert.IsNull(hero.FindItem("DeadBody"));
            Assert.IsNull(hero.CurrentField.Items.FindByCLSID(GlobalVars.iid_DeadBody));
            Assert.IsNull(hero.CurrentField.Creatures.FindByCLSID(game.FindDataEntry("Anssk").GUID));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);

            Item Defeat(int direction)
            {
                Act(game, CreatureAction.caAttackMelee, direction);
                var corpse = (Item)field.Items.FindByCLSID(GlobalVars.iid_DeadBody);
                Assert.IsNotNull(corpse);
                Assert.AreSame(foe, corpse.Contents[0]);
                Assert.AreEqual(CreatureState.Dead, foe.State);
                Assert.AreEqual(1, corpse.Satiety);
                Act(game, CreatureAction.caMove, direction);
                Assert.AreEqual(hero.Location, corpse.Location);
                Act(game, CreatureAction.caItemPickup, corpse.UID);
                Assert.AreSame(corpse, hero.FindItem("DeadBody"));
                return corpse;
            }
        }
    }
}
