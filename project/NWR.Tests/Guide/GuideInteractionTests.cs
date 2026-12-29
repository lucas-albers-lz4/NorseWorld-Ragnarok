using System;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    // Controlled interactions from the Strategy Guide. Start with the village
    // fixture and supply the named items. Finding them is a separate route.
    [TestFixture]
    public class GuideInteractionTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

        private static NWGameSpace Start(bool fresh = true)
        {
            var game = HarnessBootstrap.Init(Root);
            if (fresh) SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            game.LoadGame(Slot);
            LogAssert.RequireLogMarkers(HarnessBootstrap.LogPath, "playerLoad(): ok",
                "terrainsLoad(): ok", "journalLoad(): ok");
            return game;
        }

        private static Item Supply(Player hero, string sign, ItemState state = ItemState.is_Normal)
        {
            var item = TestWorld.SpawnItem(hero, sign, 1, true);
            Assert.IsNotNull(item, sign);
            item.State = state;
            return item;
        }

        private static int Count(Player hero, string sign)
        {
            int n = 0;
            for (int i = 0; i < hero.Items.Count; ++i) {
                var item = hero.Items[i];
                if (item.Entry.Sign == sign) n += item.Count;
            }
            return n;
        }

        // Printed pp. 18, 23–24, 48, 60. Isolate equipment bonuses from
        // acquisition and any special powers described only by the guide.
        [Test]
        public void LostEquipment_RestoresSlotsAndBonusesExactlyOnce()
        {
            string[] signs = { "WarVest", "KnowledgeHelm", "CrystalGloves", "NorseBoots", "Amulet_Might" };
            int armor, strength, equipped;
            using (var game = Start()) {
                var hero = game.Player;
                var leather = hero.FindItem("LeatherArmor");
                if (leather != null && leather.InUse) hero.RemoveItem(leather);
                armor = hero.ArmorClass;
                strength = hero.Strength;
                foreach (string sign in signs) {
                    var item = Supply(hero, sign);
                    hero.WearItem(item);
                    Assert.IsTrue(item.InUse, sign);
                    Assert.IsNotNull(hero.Body.GetOccupiedPart(item), sign);
                }
                equipped = hero.ArmorClass;
                Assert.Greater(equipped, armor);
                Assert.AreEqual(strength + 15, hero.Strength);
                Assert.AreSame(hero.FindItem("WarVest"), hero.Effects.FindEffectByID(EffectID.eid_Immunity).Source);
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = Start(false)) {
                var hero = game.Player;
                Assert.AreEqual(equipped, hero.ArmorClass);
                Assert.AreEqual(strength + 15, hero.Strength);
                var vest = hero.FindItem("WarVest");
                Assert.AreSame(vest, hero.Effects.FindEffectByID(EffectID.eid_Immunity).Source);
                Assert.AreSame(vest, hero.Effects.FindEffectByID(EffectID.eid_Regeneration).Source);
                foreach (string sign in signs) {
                    var item = hero.FindItem(sign);
                    Assert.IsTrue(item.InUse, sign);
                    Assert.IsNotNull(hero.Body.GetOccupiedPart(item), sign);
                    hero.RemoveItem(item);
                    Assert.IsFalse(item.InUse, sign);
                    Assert.IsNull(hero.Body.GetOccupiedPart(item), sign);
                }
                Assert.AreEqual(armor, hero.ArmorClass);
                Assert.AreEqual(strength, hero.Strength);
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Immunity));
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Regeneration));
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Invulnerable));
            }
        }

        // Printed pp. 18, 60 and 64. A worn effect must still have a source.
        [Test]
        public void Ethereality_PassesRockUntilRemovedAfterReload()
        {
            using (var game = Start()) {
                var hero = game.Player;
                int x = hero.PosX - 1, y = hero.PosY;
                var field = hero.CurrentField;
                Assert.IsNull(field.FindCreature(x, y));
                field.GetTile(x, y).Background = PlaceID.pid_Rock;
                Assert.IsFalse(hero.CanMove(field, x, y));
                var amulet = Supply(hero, "Amulet_Ethereality");
                hero.WearItem(amulet);
                Assert.IsTrue(hero.CanMove(field, x, y));
                Assert.AreSame(amulet, hero.Effects.FindEffectByID(EffectID.eid_Phase).Source);
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = Start(false)) {
                var hero = game.Player;
                var amulet = hero.FindItem("Amulet_Ethereality");
                Assert.AreSame(amulet, hero.Effects.FindEffectByID(EffectID.eid_Phase).Source);
                int x = hero.PosX - 1, y = hero.PosY;
                Assert.IsTrue(hero.CanMove(hero.CurrentField, x, y));
                hero.RemoveItem(amulet);
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Phase));
                Assert.IsFalse(hero.CanMove(hero.CurrentField, x, y));
            }
        }

        // Printed pp. 32, 46 and 63. The remake heals HP after curing.
        [Test]
        public void Withering_BlocksRejuvenationUntilCured()
        {
            using (var game = Start()) {
                var hero = game.Player;
                hero.HPCur = 3;
                hero.SetAbility(AbilityID.Resist_Poison, 0);
                TestWorld.ApplyEffect(hero, EffectID.eid_Withered);
                int vials = Count(hero, "Vial");
                hero.UseItem(Supply(hero, "Potion_Rejuvenation", ItemState.is_Blessed), null);
                Assert.AreEqual(3, hero.HPCur);
                Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Poison));
                Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Withered));
                Assert.AreEqual(vials + 1, Count(hero, "Vial"));
                hero.UseItem(Supply(hero, "Potion_Curing"), null);
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Withered));
                Assert.Less(hero.HPCur, hero.HPMax_Renamed);
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var game = Start(false)) {
                var hero = game.Player;
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Withered));
                TestWorld.ApplyEffect(hero, EffectID.eid_Poisoned);
                Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Poisoned));
                hero.UseItem(Supply(hero, "Potion_Rejuvenation", ItemState.is_Blessed), null);
                Assert.AreEqual(hero.HPMax_Renamed, hero.HPCur);
                Assert.AreEqual(100, hero.GetAbility(AbilityID.Resist_Poison));
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Poisoned));
                hero.UseItem(Supply(hero, "Potion_Rejuvenation", ItemState.is_Cursed), null);
                Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Poison));
            }
        }

        // Printed p. 36. Hit a tree on this field, unlike the edge control.
        [Test]
        public void Polymorph_TreeBecomesOneFalerynAndStopsTheRay()
        {
            using (new SeededEngine(36))
            using (var game = Start()) {
                var hero = game.Player;
                var field = hero.CurrentField;
                int x = hero.PosX - 1, y = hero.PosY;
                for (int i = x - 1; i <= x; ++i) {
                    Assert.IsNull(field.FindCreature(i, y));
                    field.GetTile(i, y).Background = PlaceID.pid_Floor;
                    field.GetTile(i, y).Foreground = PlaceID.pid_Tree;
                }
                int before = field.Creatures.Count;
                var wand = Supply(hero, "Wand_Polymorph");
                wand.Bonus = 2;
                var host = (TestHost)GlobalVars.nwrHost;
                game.DoPlayerAction(CreatureAction.caItemUse, wand.UID);
                Assert.AreSame(wand, host.PendingTarget.Source);
                host.AnswerDirection(Directions.DtWest);
                Assert.IsNull(host.PendingTarget);
                Assert.AreEqual(1, wand.Bonus);
                Assert.AreEqual(before + 1, field.Creatures.Count);
                Assert.AreEqual(game.FindDataEntry("Faleryn").GUID, field.FindCreature(x, y).CLSID);
                Assert.AreNotEqual(PlaceID.pid_Tree, field.GetTile(x, y).ForeBase);
                Assert.AreEqual(PlaceID.pid_Tree, field.GetTile(x - 1, y).ForeBase);
                Assert.IsNull(field.FindCreature(x - 1, y));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
