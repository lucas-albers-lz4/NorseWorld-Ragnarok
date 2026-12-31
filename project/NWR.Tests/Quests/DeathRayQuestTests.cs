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

        private static NWGameSpace PrepareLane(int length)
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

        private static NWCreature Place(NWGameSpace game, int id, int distance)
        {
            var actor = game.FindCreature(id);
            Assert.IsNotNull(actor, game.GetDataEntry(id).Sign);
            actor.TransferTo(GlobalVars.Layer_Midgard, 4, 4, 20 - distance, 10, StaticData.MapArea, true, false);
            Assert.AreSame(actor, game.Player.CurrentField.FindCreature(20 - distance, 10));
            Assert.AreEqual(CreatureState.Alive, actor.State);
            return actor;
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
        public void Valhalla_DeathCurrentlyKillsReflectorAndAbsorberButSparesResistantAttackers()
        {
            using (new SeededEngine(59))
            using (var game = PrepareLane(4)) {
                game.DoRagnarok();
                var field = game.GetField(GlobalVars.Layer_Asgard, 0, 0);
                var names = new[] { "Shadow", "Nidslacr", "Wizard", "HelDragon" };
                var actors = new NWCreature[names.Length];
                for (int i = 0; i < names.Length; i++) {
                    var actor = (NWCreature)field.Creatures.FindByCLSID(game.FindDataEntry(names[i]).GUID);
                    Assert.IsNotNull(actor, names[i]);
                    actor.TransferTo(GlobalVars.Layer_Midgard, 4, 4, 19 - i, 10, StaticData.MapArea, true, false);
                    Assert.AreSame(actor, game.Player.CurrentField.FindCreature(19 - i, 10));
                    actors[i] = actor;
                }
                Assert.Greater(actors[2].GetAbility(AbilityID.Ab_RayReflect), 0);
                Assert.Greater(actors[3].GetAbility(AbilityID.Ab_RayAbsorb), 0);
                Fire(game);
                Assert.AreEqual(CreatureState.Undead, actors[0].State, "Shadow");
                Assert.AreEqual(CreatureState.Alive, actors[1].State, "Nidslacr");
                Assert.AreEqual(CreatureState.Dead, actors[2].State, "Wizard");
                Assert.AreEqual(CreatureState.Dead, actors[3].State, "HelDragon");
            }
        }

        // Current behavior before #136. Test the beam stop separately from kill credit.
        [Test]
        public void Balder_DeathCurrentlyPassesHela()
        {
            using (new SeededEngine(59))
            using (var game = PrepareLane(2)) {
                var hela = Place(game, GlobalVars.cid_Hela, 1);
                Assert.Greater(hela.GetAbility(AbilityID.Ab_RayAbsorb), 0);
                var rat = game.Player.CurrentField.AddCreature(18, 10, game.FindDataEntry("Rat").GUID);
                Fire(game);
                Assert.AreEqual(CreatureState.Alive, hela.State);
                Assert.AreEqual(CreatureState.Dead, rat.State);
                Assert.IsNull(game.FindCreature(GlobalVars.cid_Balder));
            }
        }

        [Test]
        public void Balder_DirectDeathKillsThokkWithoutSoulCredit()
        {
            using (new SeededEngine(59))
            using (var game = PrepareLane(2)) {
                var ring = game.Player.FindItem("Ring_SoulTrapping");
                game.Player.WearItem(ring);
                Assert.IsTrue(ring.InUse);
                Assert.AreEqual(0, ring.Bonus);
                var thokk = Place(game, GlobalVars.cid_Thokk, 1);
                Assert.IsNull(thokk.LastAttacker);
                Fire(game);
                Assert.AreEqual(CreatureState.Dead, thokk.State);
                Assert.IsNull(thokk.LastAttacker);
                Assert.AreEqual(0, ring.Bonus);
                Assert.IsNull(game.FindCreature(GlobalVars.cid_Balder));
            }
        }
    }
}
