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

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class DeathRayTests
    {
        // WAND-08. Observe the directed item command before actors can move.
        [Test]
        public void DeathWand_PassesResistanceButStopsAtActiveDefensesAndTrees()
        {
            CheckLane(AbilityID.Ab_None, CreatureState.Dead);
            CheckLane(AbilityID.Resist_DeathRay, CreatureState.Alive);
            CheckLane(AbilityID.Resist_Ray, CreatureState.Alive);
            CheckLane(AbilityID.Ab_RayReflect, CreatureState.Alive);
            CheckLane(AbilityID.Ab_RayAbsorb, CreatureState.Alive, expectedHP: 60);
            CheckLane(AbilityID.Ab_RayAbsorb, CreatureState.Alive, hp: 99, expectedHP: 100);
            CheckLane(AbilityID.Ab_RayAbsorb, CreatureState.Alive, hp: 105, expectedHP: 105);
            CheckLane(AbilityID.Ab_RayAbsorb, CreatureState.Alive, hp: 3, max: 7, expectedHP: 4);
            CheckLane(AbilityID.Ab_None, CreatureState.Alive, tree: 1);
            CheckLane(AbilityID.Ab_None, CreatureState.Dead, tree: 2);
        }

        private static void CheckLane(AbilityID defense, CreatureState firstState, int tree = 0, int hp = 50, int max = 100, int expectedHP = 50)
        {
            using (new SeededEngine(81))
            using (var game = HarnessBootstrap.Init(AppDomain.CurrentDomain.BaseDirectory)) {
                SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
                game.LoadGame(SaveLoadScenarios.TestSlot);
                var hero = game.Player;
                var field = hero.CurrentField;
                for (int i = 1; i <= 4; i++) {
                    Assert.IsNull(field.FindCreature(hero.PosX - i, hero.PosY));
                    var tile = field.GetTile(hero.PosX - i, hero.PosY);
                    tile.Background = PlaceID.pid_Floor;
                    tile.Foreground = PlaceID.pid_Undefined;
                    if (i == tree || i == 4) tile.Foreground = PlaceID.pid_Tree;
                }
                int rat = game.FindDataEntry("Rat").GUID;
                var first = field.AddCreature(hero.PosX - (tree == 1 ? 2 : 1), hero.PosY, rat);
                var second = field.AddCreature(hero.PosX - 3, hero.PosY, rat);
                first.HPMax = max;
                first.HPCur = hp;
                second.HPMax = 100;
                second.HPCur = 50;
                if (defense != AbilityID.Ab_None) {
                    first.SetAbility(defense, 100);
                    Assert.AreEqual(100, first.GetAbility(defense));
                    Assert.AreEqual(0, second.GetAbility(defense));
                }
                // Keep the two 100-HP rat kills below the level-up heal threshold.
                hero.Level = 10;
                int before = hero.HPCur;
                int xp = hero.Experience;
                Fire(game);
                bool reflected = defense == AbilityID.Ab_RayReflect;
                bool absorbed = defense == AbilityID.Ab_RayAbsorb;
                Assert.AreEqual(reflected ? CreatureState.Dead : CreatureState.Alive, hero.State);
                if (!reflected) Assert.AreEqual(before, hero.HPCur);
                Assert.AreEqual(firstState, first.State, defense.ToString());
                int rewards = firstState == CreatureState.Dead ? hero.GetAttackExp(first) : 0;
                if (tree == 0 && !absorbed && !reflected) rewards += hero.GetAttackExp(second);
                Assert.AreEqual(xp + rewards, hero.Experience);
                if (firstState == CreatureState.Alive) Assert.AreEqual(expectedHP, first.HPCur);
                Assert.AreEqual(tree != 0 || absorbed || reflected ? CreatureState.Alive : CreatureState.Dead, second.State);
                if (tree != 0) {
                    Assert.AreEqual(50, second.HPCur);
                    Assert.AreEqual(PlaceID.pid_Tree, field.GetTile(hero.PosX - tree, hero.PosY).ForeBase);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        private static void Fire(NWGameSpace game)
        {
            var wand = TestWorld.SpawnItem(game.Player, "Wand_Death", 1, true);
            wand.State = ItemState.is_Normal;
            wand.Bonus = 2;
            var host = (TestHost)GlobalVars.nwrHost;
            game.DoPlayerAction(CreatureAction.caItemUse, wand.UID);
            Assert.AreSame(wand, host.PendingTarget.Source);
            host.AnswerDirection(Directions.DtWest);
            Assert.IsNull(host.PendingTarget);
            Assert.AreEqual(1, wand.Bonus);
        }

        [Test]
        public void DeathWand_ReturnUsesRemainingRangeAndChecksEachSquare()
        {
            foreach (string mode in new[] { "short", "exact", "shield", "resist", "absorb", "second life" }) {
                using (new SeededEngine(81)) {
                    SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
                    using var game = TravelTests.Load(SaveLoadScenarios.TestSlot);
                    var hero = game.Player;
                    var field = hero.CurrentField;
                    int x = hero.PosX, y = hero.PosY, rat = game.FindDataEntry("Rat").GUID;
                    for (int i = 1; i <= 4; i++) {
                        Assert.IsNull(field.FindCreature(x - i, y));
                        field.GetTile(x - i, y).Background = PlaceID.pid_Floor;
                        field.GetTile(x - i, y).Foreground = PlaceID.pid_Undefined;
                    }

                    var middle = field.AddCreature(x - 1, y, rat);
                    middle.AddEffect(EffectID.eid_Immortal, ItemState.is_Normal, EffectAction.ea_Persistent, 10, "");
                    var mirror = field.AddCreature(x - 3, y, rat);
                    mirror.SetAbility(AbilityID.Ab_RayReflect, 1);
                    mirror.SetAbility(AbilityID.Ab_RayAbsorb, 1);
                    mirror.SetAbility(AbilityID.Resist_Ray, 1);
                    mirror.HPCur = 1;
                    var behind = field.AddCreature(x - 4, y, rat);

                    var shield = TestWorld.SpawnItem(hero, "MirrorShield", 1, true);
                    if (mode == "shield") {
                        hero.WearItem(shield);
                        Assert.AreSame(shield, hero.GetItemByEquipmentKind(BodypartType.bp_LHand));
                    }
                    hero.AddEffect(EffectID.eid_Invulnerable, ItemState.is_Normal, EffectAction.ea_Persistent, 10, "");
                    if (mode != "exact") hero.AddEffect(EffectID.eid_Immortal, ItemState.is_Normal, EffectAction.ea_Persistent, 10, "");
                    if (mode == "resist" || mode == "absorb") hero.SetAbility(AbilityID.Resist_DeathRay, 1);
                    if (mode == "absorb") hero.SetAbility(AbilityID.Ab_RayAbsorb, 1);
                    hero.HPMax = 100;
                    hero.HPCur = 41;
                    int turn = hero.Turn, heroXP = hero.Experience, mirrorLevel = mirror.Level;
                    int mirrorXP = mirror.Experience + mirror.GetAttackExp(middle);
                    if (mode == "exact") mirrorXP += mirror.GetAttackExp(hero);
                    var data = EffectsData.dbEffects[(int)EffectID.eid_Death];
                    var saved = data.Magnitude;
                    try {
                        // First tile plus four reaches the intervening rat twice, five reaches the hero.
                        int range = mode == "short" ? 4 : 5;
                        data.Magnitude = new MNXRange(range, range);
                        Fire(game);
                    } finally {
                        data.Magnitude = saved;
                    }
                    Assert.AreEqual(CreatureState.Alive, behind.State, mode);
                    Assert.AreEqual(CreatureState.Alive, mirror.State, mode);
                    // A lethal return can level the reflector and refill its HP.
                    Assert.AreEqual(mirror.Level == mirrorLevel ? 1 : mirror.HPMax_Renamed, mirror.HPCur, mode);
                    Assert.AreEqual(CreatureState.Dead, middle.State, mode);
                    Assert.AreSame(mirror, middle.LastAttacker);
                    if (mode == "exact") Assert.AreSame(mirror, hero.LastAttacker);
                    Assert.AreEqual(mirrorXP, mirror.Experience, mode);
                    Assert.AreEqual(heroXP, hero.Experience, mode);
                    Assert.IsNull(middle.Effects.FindEffectByID(EffectID.eid_Immortal));
                    Assert.AreEqual(mode == "exact" ? CreatureState.Dead : CreatureState.Alive, hero.State, mode);
                    var messages = ((TestHost)GlobalVars.nwrHost).Messages;
                    Assert.AreEqual(mode == "shield", messages.Contains(BaseLocale.GetStr(RS.rs_RayDissipates)), mode);
                    if (mode != "exact") {
                        Assert.AreEqual(mode == "absorb" ? 51 : 41, hero.HPCur, mode);
                        Assert.AreEqual(mode != "second life", hero.Effects.FindEffectByID(EffectID.eid_Immortal) != null, mode);
                        Assert.AreEqual(TurnState.Done, game.TurnState);
                        game.ProcessGameStep();
                        Assert.AreEqual(turn + 1, hero.Turn);
                    }
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }
    }
}
