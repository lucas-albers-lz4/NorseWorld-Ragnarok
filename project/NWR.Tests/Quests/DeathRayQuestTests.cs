using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Universe;
using ZRLib.Core;

namespace NWR.Tests.Quests
{
    [TestFixture]
    public class DeathRayQuestTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;

        internal static NWGameSpace PrepareLane(int length)
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            var game = TravelTests.Load(Slot);
            var hero = game.Player;
            hero.TransferTo(GlobalVars.Layer_Midgard, 4, 4, 20, 10, StaticData.MapArea, true, false);
            for (int i = 1; i <= length + 1; i++) {
                Assert.IsNull(hero.CurrentField.FindCreature(20 - i, 10));
                var tile = hero.CurrentField.GetTile(20 - i, 10);
                tile.Background = PlaceID.pid_Grass;
                tile.Foreground = (ushort)(i > length ? PlaceID.pid_Tree : PlaceID.pid_Undefined);
            }
            return game;
        }

        internal static NWCreature Place(NWGameSpace game, int id, int distance)
        {
            var actor = game.FindCreature(id);
            Assert.IsNotNull(actor, game.GetDataEntry(id).Sign);
            actor.TransferTo(GlobalVars.Layer_Midgard, 4, 4, 20 - distance, 10, StaticData.MapArea, true, false);
            Assert.AreSame(actor, game.Player.CurrentField.FindCreature(20 - distance, 10));
            Assert.AreEqual(CreatureState.Alive, actor.State);
            return actor;
        }

        internal static void Fire(NWGameSpace game)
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
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void Ragnarok_DeathPassesAllTenDecidingActors()
        {
            using (new SeededEngine(59))
            using (var game = PrepareLane(11)) {
                game.DoRagnarok();
                var ids = new[] { GlobalVars.cid_Heimdall, GlobalVars.cid_Thor, GlobalVars.cid_Tyr,
                    GlobalVars.cid_Freyr, GlobalVars.cid_Odin, GlobalVars.cid_Jormungand,
                    GlobalVars.cid_Garm, GlobalVars.cid_Loki, GlobalVars.cid_Surtr, GlobalVars.cid_Fenrir };
                var actors = new NWCreature[ids.Length];
                for (int i = 0; i < ids.Length; i++) actors[i] = Place(game, ids[i], i + 1);
                var rat = game.Player.CurrentField.AddCreature(9, 10, game.FindDataEntry("Rat").GUID);
                Fire(game);
                foreach (var actor in actors) Assert.AreEqual(CreatureState.Alive, actor.State, actor.Entry.Sign);
                Assert.AreEqual(CreatureState.Dead, rat.State);
            }
        }

        [Test]
        public void Guardians_GymirKeepsMimmingButAspenthDropsGjall()
        {
            using (new SeededEngine(59))
            using (var game = PrepareLane(2)) {
                var gymir = Place(game, GlobalVars.cid_Gymir, 1);
                var aspenth = Place(game, GlobalVars.cid_Aspenth, 2);
                var horn = aspenth.FindItem("Gjall");
                Assert.IsNotNull(horn);
                Fire(game);
                Assert.AreEqual(CreatureState.Alive, gymir.State);
                Assert.IsNotNull(gymir.FindItem("Mimming"));
                Assert.AreEqual(CreatureState.Dead, aspenth.State);
                Assert.AreSame(horn, game.Player.CurrentField.Items.FindByCLSID(GlobalVars.iid_Gjall));
            }
        }

        [Test]
        public void Valhalla_WizardReflectsAndHelDragonAbsorbsBehindResistantAttackers()
        {
            CheckReinforcements("Wizard");
            CheckReinforcements("HelDragon");
        }

        private static void CheckReinforcements(string defender)
        {
            using (new SeededEngine(59))
            using (var game = PrepareLane(4)) {
                game.DoRagnarok();
                var field = game.GetField(GlobalVars.Layer_Asgard, 0, 0);
                var names = new[] { "Shadow", "Nidslacr", defender };
                var actors = new NWCreature[names.Length];
                for (int i = 0; i < names.Length; i++) {
                    var actor = (NWCreature)field.Creatures.FindByCLSID(game.FindDataEntry(names[i]).GUID);
                    Assert.IsNotNull(actor, names[i]);
                    actor.TransferTo(GlobalVars.Layer_Midgard, 4, 4, 19 - i, 10, StaticData.MapArea, true, false);
                    Assert.AreSame(actor, game.Player.CurrentField.FindCreature(19 - i, 10));
                    actors[i] = actor;
                }
                var rat = game.Player.CurrentField.AddCreature(16, 10, game.FindDataEntry("Rat").GUID);
                actors[2].HPCur = 1;
                Fire(game);
                Assert.AreEqual(CreatureState.Alive, rat.State);
                Assert.AreEqual(CreatureState.Alive, actors[2].State);
                Assert.AreEqual(defender == "Wizard" ? CreatureState.Dead : CreatureState.Alive, game.Player.State);
                Assert.AreEqual(defender == "Wizard" ? 1 : 1 + actors[2].HPMax_Renamed / 10, actors[2].HPCur);
                Assert.AreEqual(CreatureState.Undead, actors[0].State, "Shadow");
                Assert.AreEqual(CreatureState.Alive, actors[1].State, "Nidslacr");
            }
        }

        [Test]
        public void Balder_HelaAbsorbsDeathBeforeItCanReachAnotherTarget()
        {
            using (new SeededEngine(59))
            using (var game = PrepareLane(2)) {
                var hela = Place(game, GlobalVars.cid_Hela, 1);
                hela.HPCur = 1;
                var rat = game.Player.CurrentField.AddCreature(18, 10, game.FindDataEntry("Rat").GUID);
                Fire(game);
                Assert.AreEqual(CreatureState.Alive, hela.State);
                Assert.AreEqual(1 + hela.HPMax_Renamed / 10, hela.HPCur);
                Assert.AreEqual(CreatureState.Alive, rat.State);
                Assert.IsNull(game.FindCreature(GlobalVars.cid_Balder));
            }
        }

        [Test]
        public void Balder_DirectDeathCapturesThokk_ReloadAndOfferToHela()
        {
            using (new SeededEngine(59)) {
                int earned;
                using (var game = PrepareLane(2)) {
                    var hero = game.Player;
                    var ring = hero.FindItem("Ring_SoulTrapping");
                    hero.WearItem(ring);
                    Assert.IsTrue(ring.InUse);
                    Assert.AreEqual(0, ring.Bonus);
                    var thokk = Place(game, GlobalVars.cid_Thokk, 1);
                    Assert.IsNull(thokk.LastAttacker);
                    earned = hero.Experience + hero.GetAttackExp(thokk);
                    int knowledge = (hero.Memory.Find("Thokk") as Knowledge)?.RefsCount ?? 0;
                    int turn = hero.Turn;
                    Fire(game);
                    Assert.AreEqual(CreatureState.Dead, thokk.State);
                    Assert.AreSame(hero, thokk.LastAttacker);
                    Assert.AreEqual(GlobalVars.cid_Thokk, ring.Bonus);
                    Assert.AreEqual(earned, hero.Experience);
                    Assert.AreEqual(knowledge + 1, ((Knowledge)hero.Memory.Find("Thokk")).RefsCount);
                    game.ProcessGameStep();
                    Assert.AreEqual(turn + 1, hero.Turn);
                    QuestAcquisitionTests.Act(game, CreatureAction.caItemRemove, ring.UID);
                    Assert.IsFalse(ring.InUse);
                    game.SaveGame(Slot);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var game = TravelTests.Load(Slot)) {
                    var hero = game.Player;
                    var ring = hero.FindItem("Ring_SoulTrapping");
                    Assert.AreEqual(earned, hero.Experience);
                    Assert.IsFalse(ring.InUse);
                    Assert.AreEqual(GlobalVars.cid_Thokk, ring.Bonus);
                    Assert.IsNull(game.FindCreature(GlobalVars.cid_Balder));
                    TestWorld.ApplyEffect(hero, NWR.Effects.EffectID.eid_Invulnerable);
                    var hela = TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_Hela);
                    QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
                    Assert.AreSame(ring, hela.FindItem("Ring_SoulTrapping"));
                    Assert.AreSame(hela, ring.Owner);
                    Assert.IsNull(hero.FindItem("Ring_SoulTrapping"));
                    Assert.IsTrue(QuestValidationTests.RequireQuest(game, GlobalVars.iid_SoulTrapping_Ring).IsComplete);
                    var balder = game.FindCreature(GlobalVars.cid_Balder);
                    Assert.IsNotNull(balder);
                    Assert.AreEqual(CreatureState.Alive, balder.State);
                    Assert.AreSame(game.GetField(GlobalVars.Layer_Asgard, 1, 0), balder.CurrentField);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void DirectDeath_ReplacesStaleAttackerAndOnlyOverwritesWornRing()
        {
            foreach (bool worn in new[] { false, true }) {
                using (new SeededEngine(59))
                using (var game = PrepareLane(2)) {
                    var hero = game.Player;
                    var ring = hero.FindItem("Ring_SoulTrapping");
                    if (worn) hero.WearItem(ring);
                    else hero.RemoveItem(ring);
                    Assert.AreEqual(worn, ring.InUse);
                    ring.Bonus = GlobalVars.cid_Thokk;
                    var rat = hero.CurrentField.AddCreature(19, 10, game.FindDataEntry("Rat").GUID);
                    rat.LastAttacker = game.FindCreature(GlobalVars.cid_Hela);
                    Assert.IsNotNull(rat.LastAttacker);
                    Fire(game);
                    Assert.AreEqual(CreatureState.Dead, rat.State);
                    Assert.AreSame(hero, rat.LastAttacker);
                    Assert.AreEqual(worn, ring.InUse);
                    Assert.AreEqual(worn ? rat.CLSID : GlobalVars.cid_Thokk, ring.Bonus);
                }
            }
        }

        [Test]
        public void DirectDeath_AllyAndEnemyShotsDoNotCreditPreviousPlayerAttack()
        {
            foreach (bool ally in new[] { true, false }) {
                using (new SeededEngine(59))
                using (var game = PrepareLane(2))
                using (var aim = new NWR.Effects.EffectExt()) {
                    var hero = game.Player;
                    var ring = hero.FindItem("Ring_SoulTrapping");
                    hero.WearItem(ring);
                    Assert.IsTrue(ring.InUse);
                    int xp = hero.Experience;
                    hero.Alignment = Alignment.am_Lawful_Good;
                    var caster = hero.CurrentField.AddCreature(19, 10, game.FindDataEntry("Swordsman").GUID);
                    caster.Alignment = ally ? Alignment.am_Lawful_Good : Alignment.am_Lawful_Evil;
                    if (ally) caster.IsMercenary = true;
                    Assert.AreEqual(ally, caster.Mercenary);
                    Assert.AreEqual(!ally, caster.IsEnemy(hero));
                    var thokk = Place(game, GlobalVars.cid_Thokk, 2);
                    thokk.LastAttacker = hero;
                    var wand = Item.CreateItem(caster, game.FindDataEntry("Wand_Death").GUID, true);
                    wand.State = ItemState.is_Normal;
                    wand.Bonus = 2;
                    aim.ReqParams = new NWR.Effects.EffectParams(NWR.Effects.EffectParams.ep_Direction);
                    aim.SetParam(NWR.Effects.EffectParams.ep_Direction, Directions.DtWest);
                    caster.UseItem(wand, aim);
                    Assert.AreEqual(1, wand.Bonus);
                    Assert.AreEqual(CreatureState.Dead, thokk.State);
                    Assert.AreSame(caster, thokk.LastAttacker);
                    Assert.AreEqual(GlobalVars.cid_Thokk, ring.Bonus);
                    Assert.AreEqual(xp, hero.Experience);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }
    }
}
