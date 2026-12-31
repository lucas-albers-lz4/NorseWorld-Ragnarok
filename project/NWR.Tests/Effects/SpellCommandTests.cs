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
using ZRLib.Map;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Effects
{
    // SPELL-04 / #91. Characterize the command behind the menu. The menu
    // itself hides underfunded spells. The four unfinished effects may change.
    [TestFixture]
    public class SpellCommandTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static TestHost Host => (TestHost)GlobalVars.nwrHost;

        private static void Finish(NWGameSpace game, int turn, int mana)
        {
            Assert.IsNull(Host.PendingTarget);
            game.ProcessGameStep();
            FieldPlay.RequireSurvival(game.Player, turn);
            Assert.AreEqual(turn + 1, game.Player.Turn);
            Assert.AreEqual(mana, game.Player.MPCur);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static void BeginCast(NWGameSpace game, EffectID spell, int? target)
        {
            FieldPlay.RequireControl(game);
            game.Player.MPCur = game.Player.MPMax;
            Host.Messages.Clear();
            game.DoPlayerAction(CreatureAction.caSpellUse, (int)spell);
            Assert.AreEqual(0, game.Player.MPCur, spell.ToString());
            if (target.HasValue) {
                Assert.IsNotNull(Host.PendingTarget);
                Assert.AreEqual(spell, Host.PendingTarget.EffID);
                Assert.IsTrue(Host.PendingTarget.Ext.IsRequire(target.Value));
            }
        }

        private static void Cast(EffectID spell, int level, int cost, Action<Player> check,
            int? target = null, Action<Player> prepare = null)
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            using (new SeededEngine(91))
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                var rec = EffectsData.dbEffects[(int)spell];
                Assert.AreEqual(level, rec.LevReq, spell.ToString());
                Assert.AreEqual(cost, rec.MPReq, spell.ToString());
                hero.SetSkill(SkillID.Sk_Spellcasting, level);
                hero.MPMax = cost;
                hero.MPCur = cost - 1;
                FieldPlay.RequireControl(game);
                int count = hero.CurrentField.Creatures.Count;
                Host.Messages.Clear();
                game.DoPlayerAction(CreatureAction.caSpellUse, (int)spell);
                CollectionAssert.Contains(Host.Messages, BaseLocale.GetStr(RS.rs_NoEnergyToSpellcast));
                Assert.IsNull(hero.Memory.Find("RecallPos"));
                Assert.AreEqual(count, hero.CurrentField.Creatures.Count);
                Finish(game, 0, cost - 1);

                // Restore the exact cost independently for cancellation and use.
                if (target.HasValue) {
                    BeginCast(game, spell, target);
                    Host.CancelTarget();
                    CollectionAssert.DoesNotContain(Host.Messages, BaseLocale.GetStr(RS.rs_TouchNowDrawsEnergy));
                    Finish(game, 1, 0);
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }

                prepare?.Invoke(hero);
                int turn = hero.Turn;
                BeginCast(game, spell, target);
                // Inspect impact before recovery or a monster turn changes HP.
                check(hero);
                Finish(game, turn, 0);
            }

            // The successful cast used a fresh MP allowance after the save.
            // Reload the cancelled request and check that its cost persisted.
            if (target.HasValue) {
                using (var loaded = TravelTests.Load()) {
                    Assert.AreEqual(2, loaded.Player.Turn);
                    Assert.AreEqual(0, loaded.Player.MPCur);
                    Assert.AreEqual(cost, loaded.Player.MPMax);
                    Assert.AreEqual(level, loaded.Player.GetSkill(SkillID.Sk_Spellcasting));
                    Assert.IsNull(Host.PendingTarget);
                    FieldPlay.RequireControl(loaded);
                }
            }
        }

        // SPELL-06 / #91. The map uses the base field of view, while
        // IsAvailable uses the shorter Survey in a dark field.
        private static void CheckGuardianSight(NWGameSpace game, string stage)
        {
            var hero = game.Player;
            var temple = hero.CurrentField;
            Assert.AreEqual(GlobalVars.Land_Temple, temple.LandID);
            Assert.IsTrue(temple.Dark);
            Assert.AreEqual(new BSLib.ExtPoint(14, 15), hero.Location);
            Assert.AreEqual(2, hero.Survey, stage);
            foreach (int distance in new[] { 2, 4, 6 }) {
                int y = hero.PosY - distance;
                string label = stage + ", distance " + distance;
                var guard = (NWCreature)temple.FindCreature(14, y);
                Assert.IsNotNull(guard, label);
                Assert.AreEqual("Guardian", guard.Entry.Sign, label);
                Assert.IsTrue(temple.LineOfSight(14, 15, 14, y), label);
                Assert.AreEqual(distance == 2, hero.IsAvailable(guard, true), label);
                var tile = temple.GetTile(14, y);
                Assert.AreEqual(distance <= 4, tile.HasState(BaseTile.TS_SEEN), label);
                Assert.AreEqual(distance <= 4, game.IsCreatureVisible(guard, tile), label);
            }
        }

        [Test]
        public void Infravision_TempleAmuletAndSpellLeaveGuardianSightUnchanged()
        {
            string root = AppDomain.CurrentDomain.BaseDirectory;
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", Slot);
            using (new SeededEngine(91))
            using (var game = TravelTests.Load()) {
                var hero = game.Player;
                var temple = game.GetField(GlobalVars.Layer_Svartalfheim3, 1, 2);
                // Clear a lane through two original Guardians and move a third
                // beyond sight. Keep all three still during the comparison.
                for (int y = 9; y <= 15; y++) {
                    temple.GetTile(14, y).Background = PlaceID.pid_Floor;
                    temple.GetTile(14, y).Foreground = PlaceID.pid_Undefined;
                }
                Assert.IsNull(temple.FindCreature(14, 9));
                var far = (NWCreature)temple.FindCreature(8, 10);
                far.TransferTo(temple.Layer.EntryID, 1, 2, 14, 9, StaticData.MapArea, true, false);
                foreach (int y in new[] { 9, 11, 13 }) {
                    var guard = (NWCreature)temple.FindCreature(14, y);
                    guard.SpeedMod = -guard.Speed;
                    guard.Stamina = 0;
                }
                Assert.AreEqual(PlaceID.pid_HoleUp, temple.GetTile(13, 10).ForeBase);
                hero.TransferTo(temple.Layer.EntryID, 1, 2, 13, 10, StaticData.MapArea, true, false);
                var amulet = CollectAt(hero, "Amulet_Infravision", 13, 10);
                hero.TransferTo(hero.LayerID, 1, 2, 14, 15, StaticData.MapArea, true, false);

                // Wait after each action to refresh the circular field of view.
                Act(game, CreatureAction.caWait, 0);
                CheckGuardianSight(game, "in pack");
                Act(game, CreatureAction.caItemWear, amulet.UID);
                Assert.AreSame(amulet, hero.GetItemByEquipmentKind(BodypartType.bp_Neck));
                Act(game, CreatureAction.caWait, 0);
                CheckGuardianSight(game, "worn");
                Act(game, CreatureAction.caItemRemove, amulet.UID);
                Assert.IsNull(hero.GetItemByEquipmentKind(BodypartType.bp_Neck));
                Act(game, CreatureAction.caWait, 0);
                CheckGuardianSight(game, "removed");
                hero.SetSkill(SkillID.Sk_Spellcasting, 4);
                hero.MPMax = hero.MPCur = 12;
                Act(game, CreatureAction.caSpellUse, (int)EffectID.eid_Infravision);
                Assert.AreEqual(0, hero.MPCur);
                CheckGuardianSight(game, "cast");
                Act(game, CreatureAction.caWait, 0);
                CheckGuardianSight(game, "after wait");
                game.SaveGame(Slot);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
            using (var loaded = HarnessBootstrap.Init(root)) {
                // Match WaitTurn's view on arrival, before any Guardian can move.
                Host.CircularFOV = true;
                loaded.LoadGame(Slot);
                Assert.AreEqual(0, loaded.Player.MPCur);
                Assert.IsNotNull(loaded.Player.FindItem("Amulet_Infravision"));
                Assert.IsNull(loaded.Player.GetItemByEquipmentKind(BodypartType.bp_Neck));
                CheckGuardianSight(loaded, "reload");
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void SixSpells_RejectShortManaAndSpendExactCostEvenOnCancellation()
        {
            Cast(EffectID.eid_SetRecall, 1, 1, hero => Assert.IsNotNull(hero.Memory.Find("RecallPos")));
            Cast(EffectID.eid_IllusorySelf, 3, 6, hero => {
                var actors = hero.CurrentField.Creatures;
                Assert.IsTrue(actors[actors.Count - 1].Illusion);
            });
            int range = 0;
            Cast(EffectID.eid_Infravision, 4, 12, hero => {
                Assert.AreEqual(range, hero.Survey);
                Assert.IsFalse(hero.IsSeen(hero.PosX + range + 1, hero.PosY, true));
            }, prepare: hero => {
                var cave = GlobalVars.nwrGame.GetField(GlobalVars.Layer_Svartalfheim1, 1, 2);
                Assert.IsTrue(cave.Dark);
                Assert.IsNull(cave.FindCreature(1, 1));
                for (int x = 1; x <= 12; x++) {
                    cave.GetTile(x, 1).Background = PlaceID.pid_Floor;
                    cave.GetTile(x, 1).Foreground = PlaceID.pid_Undefined;
                }
                hero.TransferTo(GlobalVars.Layer_Svartalfheim1, 1, 2, 1, 1, StaticData.MapArea, true, false);
                range = hero.Survey;
                Assert.That(range, Is.InRange(1, 10));
                Assert.IsTrue(hero.IsSeen(hero.PosX + range, hero.PosY, true));
                Assert.IsFalse(hero.IsSeen(hero.PosX + range + 1, hero.PosY, true));
            });
            Cast(EffectID.eid_Reflect, 5, 11, hero => {
                CollectionAssert.Contains(Host.Messages, BaseLocale.GetStr(RS.rs_YouNowReflect));
                Assert.AreEqual(0, hero.GetAbility(AbilityID.Ab_RayReflect));
                var guard = TestWorld.PlaceCreatureNearPlayer(GlobalVars.nwrGame, GlobalVars.cid_Guardsman);
                hero.HPMax = hero.HPCur = guard.HPMax = guard.HPCur = 100;
                var wand = Item.CreateItem(guard, hero.Space.FindDataEntry("Wand_Fire").GUID, true);
                wand.State = ItemState.is_Normal;
                wand.Bonus = 2;
                using var aim = new EffectExt();
                aim.ReqParams = new EffectParams(EffectParams.ep_Direction);
                aim.SetParam(EffectParams.ep_Direction,
                    Directions.GetDirByCoords(guard.PosX, guard.PosY, hero.PosX, hero.PosY));
                guard.UseItem(wand, aim);
                Assert.That(hero.HPCur, Is.InRange(79, 94));
                Assert.AreEqual(100, guard.HPCur);
                int hp = hero.HPCur;
                hero.SetAbility(AbilityID.Ab_RayReflect, 1);
                guard.UseItem(wand, aim);
                Assert.AreEqual(hp, hero.HPCur);
                Assert.That(guard.HPCur, Is.InRange(79, 94));
                Assert.AreEqual(0, wand.Bonus);
            });
            Cast(EffectID.eid_Entomb, 7, 13, hero => {
                var west = hero.CurrentField.GetTile(hero.PosX - 1, hero.PosY);
                var fore = west.Foreground;
                var back = west.Background;
                Host.AnswerDirection(Directions.DtWest);
                Assert.AreEqual(fore, west.Foreground);
                Assert.AreEqual(back, west.Background);
            }, EffectParams.ep_Direction);
            CheckDrawLife("Mace");
            CheckDrawLife("Gauntlets");
            CheckDrawLife(null);
        }

        private static void CheckDrawLife(string gear)
        {
            NWCreature guard = null;
            int hp = 0, maxHP = 0, guardHP = 0;
            Cast(EffectID.eid_DrawLife, 9, 11, hero => {
                Host.AnswerCreatureTarget(guard);
                CollectionAssert.Contains(Host.Messages, BaseLocale.GetStr(RS.rs_TouchNowDrawsEnergy));
                Assert.AreEqual(hp, hero.HPCur, gear);
                Assert.AreEqual(maxHP, hero.HPMax_Renamed, gear);
                Assert.AreEqual(guardHP, guard.HPCur, gear);

                // Probe contact separately, before a world tick can heal the caster.
                hero.ToHit = 100;
                guard.ArmorClass = 0;
                guard.SetAbility(AbilityID.Ab_Parry, 0);
                Assert.IsTrue(hero.AttackTo(AttackKind.Melee, guard, null, null), gear);
                Assert.Less(guard.HPCur, guardHP, gear);
                Assert.AreEqual(hp, hero.HPCur, gear);
                Assert.AreEqual(maxHP, hero.HPMax_Renamed, gear);
            }, EffectParams.ep_Creature, hero => {
                Assert.AreEqual("Mace", hero.PrimaryWeapon.Entry.Sign);
                if (gear != "Mace") {
                    hero.RemoveItem(hero.PrimaryWeapon);
                    Assert.IsNull(hero.PrimaryWeapon);
                }
                if (gear == "Gauntlets") {
                    var gloves = TestWorld.SpawnItem(hero, gear, 1, true);
                    gloves.State = ItemState.is_Normal;
                    hero.WearItem(gloves);
                    Assert.AreSame(gloves, hero.GetItemByEquipmentKind(BodypartType.bp_Hands));
                } else {
                    Assert.IsNull(hero.GetItemByEquipmentKind(BodypartType.bp_Hands));
                }
                guard = TestWorld.PlaceCreatureNearPlayer(GlobalVars.nwrGame, GlobalVars.cid_Guardsman);
                maxHP = hero.HPMax_Renamed;
                hp = hero.HPCur = maxHP - 5;
                Assert.IsTrue(guard.IsNear(hero.Location));
                guardHP = guard.HPCur = guard.HPMax = 100;
            });
        }

        // The English message specifically mentions physical attacks. Use the
        // same attack roll on either side of the cast, before a world tick.
        [Test]
        public void Reflect_MeleeStillHitsCasterAndLeavesAttackerUnharmed()
        {
            NWCreature rat = null;
            Cast(EffectID.eid_Reflect, 5, 11, hero => {
                CollectionAssert.Contains(Host.Messages, BaseLocale.GetStr(RS.rs_YouNowReflect));
                CheckRatHit(rat, hero);
            }, prepare: hero => {
                rat = TestWorld.PlaceCreatureNearPlayer(hero.Space, hero.Space.FindDataEntry("Rat").GUID);
                rat.DBMin = rat.DBMax = 8;
                hero.HPMax = hero.HPCur = 100;
                CheckRatHit(rat, hero);
            });
        }

        private static void CheckRatHit(NWCreature rat, Player hero)
        {
            int hp = hero.HPCur, attackerHP = rat.HPCur;
            Assert.IsTrue(hero.IsNear(rat.Location));
            using (new SeededEngine(1)) {
                Assert.IsTrue(rat.AttackTo(AttackKind.Melee, hero, null, null));
            }
            Assert.AreEqual(hp - 8, hero.HPCur);
            Assert.AreEqual(attackerHP, rat.HPCur);
        }

        [Test]
        public void Entomb_OpenOccupiedAndBlockedTilesRemainUnchanged()
        {
            CheckEntomb(PlaceID.pid_Floor, false);
            CheckEntomb(PlaceID.pid_Floor, true);
            CheckEntomb(PlaceID.pid_Rock, false);
        }

        private static void CheckEntomb(ushort terrain, bool occupied)
        {
            NWCreature rat = null;
            Cast(EffectID.eid_Entomb, 7, 13, hero => {
                var field = hero.CurrentField;
                int x = hero.PosX - 1, y = hero.PosY;
                Host.AnswerDirection(Directions.DtWest);
                Assert.AreEqual(terrain, field.GetTile(x, y).Background);
                Assert.AreEqual(PlaceID.pid_Undefined, field.GetTile(x, y).Foreground);
                Assert.AreSame(rat, field.FindCreature(x, y));
                if (occupied) Assert.AreEqual(CreatureState.Alive, rat.State);
            }, EffectParams.ep_Direction, hero => {
                var field = hero.CurrentField;
                int x = hero.PosX - 1, y = hero.PosY;
                Assert.IsNull(field.FindCreature(x, y));
                field.GetTile(x, y).Background = terrain;
                field.GetTile(x, y).Foreground = PlaceID.pid_Undefined;
                Assert.AreEqual(terrain == PlaceID.pid_Floor, hero.CanMove(field, x, y));
                if (occupied) {
                    rat = field.AddCreature(x, y, hero.Space.FindDataEntry("Rat").GUID);
                    Assert.IsNotNull(rat);
                }
            });
        }
    }
}
