using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Universe;
using ZRLib.Core;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class CloakDefenseTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        [Test]
        public void Cloaks_CompareIncomingFireRayAndFireTrapAfterReloadAndRemoval()
        {
            int damage = CheckFire("SilverMantle", remove: true);
            Assert.AreEqual(damage, CheckFire("SilverMantle", remove: false));
            Assert.AreEqual(damage, CheckFire("HolocaustCloak", remove: true));
            Assert.AreEqual(damage, CheckFire("HolocaustCloak", remove: false));
        }

        private static int CheckFire(string sign, bool remove)
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            using var game = TravelTests.Load();
            var hero = game.Player;
            hero.HPMax = hero.HPCur = 100;
            int armor = hero.ArmorClass;
            var cloak = TestWorld.SpawnItem(hero, sign, 1, true);
            cloak.State = ItemState.is_Normal;

            void CheckKit(bool worn)
            {
                var item = hero.FindItem(sign);
                Assert.AreEqual(worn, item.InUse);
                Assert.AreSame(worn ? item : null, hero.GetItemByEquipmentKind(BodypartType.bp_Body));
                // Generic armor contributes one beyond the listed defense (3 or 0).
                int gain = sign == "HolocaustCloak" ? 4 : 1;
                Assert.AreEqual(armor + (worn ? gain : 0), hero.ArmorClass);
                Assert.AreEqual(worn && sign == "HolocaustCloak",
                    hero.Effects.FindEffectByID(EffectID.eid_Ashes) != null);
                Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Heat));
            }

            VillageShop.Equip(game, cloak, true);
            CheckKit(true);
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            hero = game.Player;
            CheckKit(true);
            if (remove) VillageShop.Equip(game, hero.FindItem(sign), false);
            else Act(game, CreatureAction.caWait, 0);
            CheckKit(!remove);

            // A directed magical fire ray checks different defenses from a floor trap.
            var caster = hero.CurrentField.AddCreature(hero.PosX - 1, hero.PosY, game.FindDataEntry("Magician").GUID);
            var wand = Item.CreateItem(caster, game.FindDataEntry("Wand_Fire").GUID, true);
            wand.State = ItemState.is_Normal;
            wand.Bonus = 2;
            int hp = hero.HPCur;
            using (new SeededEngine(12))
            using (var aim = new EffectExt()) {
                aim.ReqParams = new EffectParams(EffectParams.ep_Direction);
                aim.SetParam(EffectParams.ep_Direction, Directions.DtEast);
                caster.UseItem(wand, aim);
            }
            Assert.AreEqual(1, wand.Bonus);
            int rayDamage = hp - hero.HPCur;
            Assert.IsTrue(rayDamage >= 6 && rayDamage <= 21);
            Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Burns));

            int y = hero.PosY - 1;
            var trap = (NWTile)hero.CurrentField.GetTile(hero.PosX, y);
            trap.Foreground = PlaceID.pid_FireTrap;
            trap.Trap_Discovered = false;
            hp = hero.HPCur;
            using (new SeededEngine(58))
                game.DoPlayerAction(CreatureAction.caMove, Directions.DtNorth);
            Assert.AreEqual(y, hero.PosY);
            Assert.IsTrue(trap.Trap_Discovered);
            bool protectedFromTrap = !remove && sign == "HolocaustCloak";
            Assert.AreEqual(!protectedFromTrap, hero.Effects.FindEffectByID(EffectID.eid_Burns) != null);
            if (protectedFromTrap) Assert.AreEqual(hp, hero.HPCur);
            else Assert.IsTrue(hp - hero.HPCur >= 25 && hp - hero.HPCur <= 45);
            Console.WriteLine("{0} removed={1} ray damage={2} trap damage={3}", sign, remove, rayDamage, hp - hero.HPCur);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            return rayDamage;
        }
    }
}
