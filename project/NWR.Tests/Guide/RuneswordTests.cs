using System;
using NUnit.Framework;
using NWR.Database;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class RuneswordTests
    {
        // Guide p. 21. No separate profession mastery state exists here.
        // Compare the starting Blacksmith and a higher Ironworking value
        // on the same save, without treating either as a mastery threshold.
        [Test]
        public void Blacksmith_ForgesRuneswordFromStartingSteelAtBothIronworkingValues()
        {
            using var seed = new SeededEngine(58);
            using var game = HarnessBootstrap.Init(AppDomain.CurrentDomain.BaseDirectory);
            game.InitBegin();
            game.SelectHero("Blacksmith", "Smith");
            game.InitEnd();
            var hero = game.Player;
            Assert.AreEqual(10, hero.Level);
            Assert.AreEqual(1, hero.GetSkill(SkillID.Sk_Ironworking));
            foreach (string sign in new[] { "Anvil", "Tongs", "Wand_Fire" }) {
                Assert.IsNotEmpty(hero.Craft.CheckSmithyTools());
                Assert.IsNotNull(TestWorld.SpawnItem(hero, sign, 1, true));
            }
            Assert.IsEmpty(hero.Craft.CheckSmithyTools());
            Assert.LessOrEqual(hero.TotalWeight, hero.MaxItemsWeight);
            var mail = hero.FindItem("ScaleMail");
            if (mail.InUse) VillageShop.Equip(game, mail, false);
            game.SaveGame(SaveLoadScenarios.TestSlot);
            Forge(game, 1);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            game.Player.SetSkill(SkillID.Sk_Ironworking, 10);
            Forge(game, 10);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static void Forge(NWGameSpace game, int skill)
        {
            var hero = game.Player;
            Assert.AreEqual(skill, hero.GetSkill(SkillID.Sk_Ironworking));
            int turn = hero.Turn;
            int charges = hero.FindItem("Wand_Fire").Bonus;
            float weight = hero.TotalWeight;
            var mail = hero.FindItem("ScaleMail");
            var ingot = hero.FindItem("Ingot");
            Assert.IsFalse(mail.InUse);
            Assert.IsNull(hero.FindItem("Runesword"));

            // Mirror the actual SkillsWindow and SmithyWindow selection checks.
            Assert.Greater(skill, 0);
            Assert.IsEmpty(hero.Craft.CheckSmithyTools());
            var recipe = (ItemEntry)game.FindDataEntry("Runesword");
            Assert.GreaterOrEqual(GlobalVars.dbWeapon.IndexOf(recipe.GUID), 0);
            Assert.IsFalse(recipe.Unique || recipe.Meta);
            using var ingredients = new EntityList<Item>(null);
            float sum = 0;
            var metal = MaterialKind.mk_None;
            ingredients.Add(ingot);
            Assert.AreEqual(Craft.RC_Ok, hero.Craft.CheckForgeIngredients(ingredients, ref sum, ref metal));
            Assert.Less(sum, recipe.Weight);
            ingredients.Add(mail);
            Assert.AreEqual(Craft.RC_Ok, hero.Craft.CheckForgeIngredients(ingredients, ref sum, ref metal));
            Assert.AreEqual(MaterialKind.mk_Steel, metal);
            Assert.AreEqual(recipe.Material, metal);
            Assert.AreEqual(43f, sum);
            Assert.LessOrEqual(recipe.Weight, sum);
            Assert.AreEqual(Craft.RC_Ok, hero.Craft.ForgeItem(ingredients, recipe.GUID));
            Assert.AreEqual(0, ingredients.Count);
            Assert.AreEqual(-1, hero.Items.IndexOf(ingot));
            Assert.AreEqual(-1, hero.Items.IndexOf(mail));

            for (int pass = 0; pass < 2; pass++) {
                if (pass == 1) {
                    game.SaveGame(9);
                    game.LoadGame(9);
                    hero = game.Player;
                }
                Assert.AreEqual(turn, hero.Turn);
                Assert.AreEqual(skill, hero.GetSkill(SkillID.Sk_Ironworking));
                Assert.IsNull(hero.FindItem("ScaleMail"));
                Assert.AreEqual(10f, hero.FindItem("Runesword").Weight);
                Assert.AreSame(hero, hero.FindItem("Runesword").Owner);
                Assert.AreEqual(33f, hero.FindItem("Ingot").Weight);
                Assert.AreEqual(weight, hero.TotalWeight);
                Assert.AreEqual(charges, hero.FindItem("Wand_Fire").Bonus);
                Assert.IsEmpty(hero.Craft.CheckSmithyTools());
            }

            if (hero.PrimaryWeapon != null) VillageShop.Equip(game, hero.PrimaryWeapon, false);
            int min = hero.DBMin, max = hero.DBMax;
            var blade = hero.FindItem("Runesword");
            VillageShop.Equip(game, blade, true);
            Assert.AreSame(blade, hero.PrimaryWeapon);
            Assert.AreEqual(min + 18, hero.DBMin);
            Assert.AreEqual(max + 45, hero.DBMax);
        }
    }
}
