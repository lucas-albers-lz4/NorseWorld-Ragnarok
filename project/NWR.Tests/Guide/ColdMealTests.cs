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

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class ColdMealTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        [Test]
        public void IceDragonAndSphere_ProtectAgainstBreathButNotCockatriceAfterReload()
        {
            Compare("IceDragon", 89, 0);
            Compare("IceSphere", 2, 0);
        }

        [Test]
        public void HelDragon_ConstitutionEndpointsAndGazeProtectionSurviveReload()
        {
            Compare("HelDragon", 87, 1);
            Compare("HelDragon", 87, 5);
        }

        private static void Compare(string sign, int nutrition, int gain)
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            using var game = TravelTests.Load();
            var hero = game.Player;
            hero.Satiety = 1000;
            int constitution = hero.Constitution;
            bool cold = sign != "HelDragon";
            Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Cold));
            Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Petrification));

            // Eat a supplied fresh body on the tile, without carrying a dragon.
            var body = new NWCreature(game, null);
            body.InitEx(game.FindDataEntry(sign).GUID, true, false);
            body.State = CreatureState.Dead;
            body.Turn = -10;
            var meal = hero.CurrentField.AddItem(hero.PosX, hero.PosY, GlobalVars.iid_DeadBody);
            meal.State = ItemState.is_Normal;
            meal.Contents.Add(body);
            Assert.AreEqual(nutrition, meal.Satiety);
            using (new SeededEngine(gain == 1 ? 14 : 4))
                game.DoPlayerAction(CreatureAction.caItemUse, meal.UID);
            Assert.AreEqual(1000 + nutrition, hero.Satiety);
            game.ProcessGameStep();
            CheckMeal();
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            hero = game.Player;
            CheckMeal();

            var dragon = hero.CurrentField.AddCreature(hero.PosX - 1, hero.PosY, game.FindDataEntry("IceDragon").GUID);
            int hp = hero.HPCur;
            using (var target = new EffectExt()) {
                target.SetParam(EffectParams.ep_Creature, hero);
                dragon.UseSkill(SkillID.Sk_Icedragon_Breath, target);
            }
            if (cold) Assert.AreEqual(hp, hero.HPCur);
            else Assert.That(hp - hero.HPCur, Is.InRange(21, 24));

            var bird = hero.CurrentField.AddCreature(hero.PosX, hero.PosY - 1, game.FindDataEntry("Cockatrice").GUID);
            Assert.IsFalse(hero.Stoning);
            bird.AttackSpecialEffect(hero);
            Assert.AreEqual(cold, hero.Stoning);
            Assert.AreEqual(!cold, hero.HasTurn());
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);

            void CheckMeal()
            {
                Assert.AreEqual(1, hero.Turn);
                Assert.AreEqual(999 + nutrition, hero.Satiety);
                Assert.AreEqual(constitution + gain, hero.Constitution);
                Assert.AreEqual(cold ? 1 : 0, hero.GetAbility(AbilityID.Resist_Cold));
                Assert.AreEqual(cold ? 0 : 1, hero.GetAbility(AbilityID.Resist_Petrification));
                Assert.IsNull(hero.CurrentField.Items.FindByCLSID(GlobalVars.iid_DeadBody));
                Assert.IsNull(hero.FindItem("DeadBody"));
            }
        }
    }
}
