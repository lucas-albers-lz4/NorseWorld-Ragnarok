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

namespace NWR.Tests.Quests
{
    [TestFixture]
    public class ElementalSoulCreditTests
    {
        private static readonly EffectID[] Rays = {
            EffectID.eid_Fire, EffectID.eid_FireVision, EffectID.eid_Flaying, EffectID.eid_Ice
        };

        private static NWGameSpace Start()
        {
            const int slot = SaveLoadScenarios.TestSlot;
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", slot);
            var game = TravelTests.Load(slot);
            var hero = game.Player;
            hero.TransferTo(GlobalVars.Layer_Midgard, 4, 4, 20, 10, StaticData.MapArea, true, false);
            for (int x = 17; x <= 19; x++) {
                var field = hero.CurrentField;
                Assert.IsNull(field.FindCreature(x, 10));
                field.GetTile(x, 10).Background = PlaceID.pid_Grass;
                field.GetTile(x, 10).Foreground = (ushort)(x == 17 ? PlaceID.pid_Tree : PlaceID.pid_Undefined);
            }
            var ring = hero.FindItem("Ring_SoulTrapping");
            hero.WearItem(ring);
            Assert.IsTrue(ring.InUse);
            ring.Bonus = GlobalVars.cid_Thokk;
            hero.Alignment = Alignment.am_Lawful_Good;
            return game;
        }

        private static NWCreature Caster(NWGameSpace game, bool ally)
        {
            var hero = game.Player;
            var caster = hero.CurrentField.AddCreature(19, 10, game.FindDataEntry("Swordsman").GUID);
            caster.Alignment = ally ? Alignment.am_Lawful_Good : Alignment.am_Lawful_Evil;
            if (ally) caster.IsMercenary = true;
            Assert.AreEqual(!ally, caster.IsEnemy(hero));
            return caster;
        }

        private static void PrimeLethalHit(NWCreature target, EffectID ray)
        {
            target.HPCur = 1;
            if (ray == EffectID.eid_Ice) {
                // Encasing ignores HP. The next 11–17 points of ice must reach 30.
                target.AddEffect(ray, ItemState.is_Normal, EffectAction.ea_Persistent, 10, "");
                target.Effects.FindEffectByID(ray).Magnitude = 19;
            }
        }

        private static void Shoot(NWCreature caster, EffectID ray, int direction = Directions.DtWest)
        {
            using var aim = new EffectExt();
            aim.ReqParams = new EffectParams(EffectParams.ep_Direction);
            aim.SetParam(EffectParams.ep_Direction, direction);
            if (ray == EffectID.eid_FireVision) {
                EffectsFactory.e_FireVision(ray, caster, null, ItemState.is_Normal, InvokeMode.im_Use, aim);
            } else {
                var sign = ray == EffectID.eid_Death ? "Wand_Death" : ray == EffectID.eid_Fire ? "Wand_Fire"
                    : ray == EffectID.eid_Ice ? "Wand_Ice" : "Wand_Flaying";
                var wand = Item.CreateItem(caster, caster.Space.FindDataEntry(sign).GUID, true);
                wand.State = ItemState.is_Normal;
                wand.Bonus = 2;
                caster.UseItem(wand, aim);
                Assert.AreEqual(1, wand.Bonus, sign);
            }
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void DirectPlayerKills_ReplaceOlderCreditWithoutExtraExperience()
        {
            foreach (var ray in Rays) {
                using var seed = new SeededEngine(136);
                using var game = Start();
                var hero = game.Player;
                var rat = hero.CurrentField.AddCreature(19, 10, game.FindDataEntry("Rat").GUID);
                rat.LastAttacker = game.FindCreature(GlobalVars.cid_Hela);
                Assert.IsNotNull(rat.LastAttacker);
                PrimeLethalHit(rat, ray);
                int xp = hero.Experience;
                Shoot(hero, ray);
                Assert.AreEqual(CreatureState.Dead, rat.State, ray.ToString());
                Assert.AreSame(hero, rat.LastAttacker);
                Assert.AreEqual(rat.CLSID, hero.FindItem("Ring_SoulTrapping").Bonus);
                Assert.AreEqual(xp, hero.Experience);
            }
        }

        [Test]
        public void AllyAndEnemyKills_ReplaceUnprotectedThokkWithoutCreditingPlayer()
        {
            foreach (var ray in Rays)
            foreach (bool ally in new[] { true, false }) {
                using var seed = new SeededEngine(136);
                using var game = Start();
                var caster = Caster(game, ally);
                var rat = game.Player.CurrentField.AddCreature(18, 10, game.FindDataEntry("Rat").GUID);
                rat.LastAttacker = game.Player;
                PrimeLethalHit(rat, ray);
                Shoot(caster, ray);
                Assert.AreEqual(CreatureState.Dead, rat.State, ray.ToString());
                Assert.AreEqual(rat.CLSID, game.Player.FindItem("Ring_SoulTrapping").Bonus, ray.ToString());
                Assert.AreSame(caster, rat.LastAttacker);
            }
        }

        [Test]
        public void ReflectedHits_KillCasterWithoutCreditingEarlierPlayerAttack()
        {
            foreach (var ray in Rays) {
                using var seed = new SeededEngine(136);
                using var game = Start();
                var caster = Caster(game, false);
                caster.LastAttacker = game.Player;
                PrimeLethalHit(caster, ray);
                var mirror = game.Player.CurrentField.AddCreature(18, 10, game.FindDataEntry("Rat").GUID);
                mirror.SetAbility(AbilityID.Ab_RayReflect, 1);
                int heroXP = game.Player.Experience, casterXP = caster.Experience, mirrorXP = mirror.Experience;
                int reward = mirror.GetAttackExp(caster);
                Shoot(caster, ray);
                Assert.AreEqual(CreatureState.Alive, mirror.State);
                // Fire Vision has no range left for a return step.
                if (ray == EffectID.eid_FireVision) {
                    Assert.AreEqual(CreatureState.Alive, caster.State);
                    Assert.AreSame(game.Player, caster.LastAttacker);
                } else {
                    Assert.AreEqual(CreatureState.Dead, caster.State, ray.ToString());
                    Assert.AreSame(mirror, caster.LastAttacker, ray.ToString());
                    mirrorXP += reward;
                }
                Assert.AreEqual(mirrorXP, mirror.Experience);
                Assert.AreEqual(casterXP, caster.Experience);
                Assert.AreEqual(heroXP, game.Player.Experience);
                Assert.AreEqual(ray == EffectID.eid_FireVision ? GlobalVars.cid_Thokk : caster.CLSID,
                    game.Player.FindItem("Ring_SoulTrapping").Bonus);
            }
        }

        [Test]
        public void MirrorShield_CreditsShooterDeathOnceAndSkipsSecondLife()
        {
            foreach (var ray in new[] { EffectID.eid_Death, EffectID.eid_Fire, EffectID.eid_Flaying, EffectID.eid_Ice })
            foreach (bool secondLife in new[] { false, true }) {
                if (secondLife && ray == EffectID.eid_Ice) continue; // Encasing bypasses Second Life.
                using var seed = new SeededEngine(136);
                using var game = Start();
                var hero = game.Player;
                var shield = TestWorld.SpawnItem(hero, "MirrorShield", 1, true);
                hero.WearItem(shield);
                Assert.AreSame(shield, hero.GetItemByEquipmentKind(BodypartType.bp_LHand));
                var caster = Caster(game, false);
                var previous = game.FindCreature(GlobalVars.cid_Hela);
                Assert.IsNotNull(previous);
                caster.LastAttacker = previous;
                PrimeLethalHit(caster, ray);
                if (secondLife)
                    caster.AddEffect(EffectID.eid_Immortal, ItemState.is_Normal, EffectAction.ea_Persistent, 10, "");
                int expected = hero.Experience + (secondLife ? 0 : hero.GetAttackExp(caster));
                int casterXP = caster.Experience, hp = hero.HPCur, level = hero.Level;
                Shoot(caster, ray, Directions.DtEast);
                Assert.AreEqual(secondLife ? CreatureState.Alive : CreatureState.Dead, caster.State, ray.ToString());
                Assert.AreSame(secondLife ? previous : hero, caster.LastAttacker, ray.ToString());
                Assert.IsNull(caster.Effects.FindEffectByID(EffectID.eid_Immortal));
                Assert.AreEqual(expected, hero.Experience, ray.ToString());
                Assert.AreEqual(casterXP, caster.Experience);
                Assert.AreEqual(level == hero.Level ? hp : hero.HPMax_Renamed, hero.HPCur);
            }
        }

        [Test]
        public void NonlethalHitsAndSecondLife_PreservePriorAttacker()
        {
            foreach (var ray in Rays)
            foreach (bool secondLife in new[] { false, true }) {
                if (secondLife && ray == EffectID.eid_Ice) continue; // Encasing uses Death directly.
                using var seed = new SeededEngine(136);
                using var game = Start();
                var caster = Caster(game, false);
                var rat = game.Player.CurrentField.AddCreature(18, 10, game.FindDataEntry("Rat").GUID);
                rat.LastAttacker = game.Player;
                rat.HPMax = rat.HPCur = 100;
                if (secondLife) {
                    rat.HPCur = 1;
                    rat.AddEffect(EffectID.eid_Immortal, ItemState.is_Normal, EffectAction.ea_Persistent, 10, "");
                }
                Shoot(caster, ray);
                Assert.AreEqual(CreatureState.Alive, rat.State, ray.ToString());
                Assert.AreSame(game.Player, rat.LastAttacker);
                if (secondLife) Assert.IsNull(rat.Effects.FindEffectByID(EffectID.eid_Immortal));
                else if (ray == EffectID.eid_Ice) Assert.IsNotNull(rat.Effects.FindEffectByID(ray));
                else Assert.Less(rat.HPCur, 100);
            }
        }
    }
}
