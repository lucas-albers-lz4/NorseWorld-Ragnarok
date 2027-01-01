using NUnit.Framework;
using NWR.Creatures;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using NWR.Universe;
using ZRLib.Core;
using static NWR.Tests.Quests.QuestAcquisitionTests;

namespace NWR.Tests.Guide
{
    // G23. Branch before leaving the Deep Caves. Keep the completed Eitri
    // route in its original slot and use the smith's paid supplies here.
    internal static class CryptRoute
    {
        internal const int Slot = 9;

        // ConnectedCaveBuilder resets the RNG before the Crypt is populated.
        // Repeat the normal population rolls for the whole Crypt column:
        // the hero enters near the southern edge, and actors can cross
        // that boundary. Keep the dungeon, gates and relic placement intact.
        internal static void GenerateInhabitants(NWGameSpace game)
        {
            using var seed = new SeededEngine(91);
            var layer = game.GetLayerByID(GlobalVars.Layer_Svartalfheim3);
            // The first population may already have rolled the unique Ghost.
            // Clearing the fields does not clear its global creation flag. Keep
            // it unavailable during this replay so every run rolls the same roster.
            game.SetVolatileState(game.FindDataEntry("Ghost").GUID, VolatileState.Created);
            for (int y = 0; y < layer.H; y++) {
                var field = layer.GetField(0, y);
                Assert.AreEqual(GlobalVars.Land_Crypt, field.LandID);
                TestWorld.ClearCreatures(field);
                UniverseBuilder.Gen_Creatures(field, -1);
            }
        }

        internal static void RecoverHelm(NWGameSpace game)
        {
            using (new SeededEngine(97)) game.LoadGame(Slot);
            using var branch = new SeededEngine(97);
            var hero = game.Player;
            var deep = game.GetField(GlobalVars.Layer_Svartalfheim2, 0, 0);
            Assert.AreSame(deep, hero.CurrentField);
            Assert.IsTrue(hero.FindItem("Ring_Invisibility").InUse);
            Assert.AreEqual(2, CountItems(hero, "Potion_Phasing"));
            var relic = LostArtifactExitTests.FindArtifact(game, GlobalVars.Land_Crypt, out var field);
            Assert.IsNotNull(relic);
            Assert.AreEqual("KnowledgeHelm", relic.Entry.Sign);
            Assert.AreSame(field, relic.Owner);
            Assert.IsNull(hero.FindItem("KnowledgeHelm"));
            GeneratedSmithTests.WalkDeep(game, 0, 0, 8, 4, returning: true);
            Act(game, CreatureAction.caMove, Directions.DtNadir);
            Assert.AreSame(field, hero.CurrentField);
            var exit = hero.Location;
            using var combat = new SeededEngine(97);
            Act(game, CreatureAction.caItemUse, hero.FindItem("Potion_Phasing").UID);
            RecoverDrop(game, relic);
            int recovered = hero.Turn;
            System.Console.WriteLine("Recovered the Knowledge Helm from the Vampire on turn " + recovered);
            GeneratedSmithTests.WalkDeep(game, 0, 0, exit.X, exit.Y, returning: true);
            Act(game, CreatureAction.caMove, Directions.DtZenith);
            Assert.AreSame(deep, hero.CurrentField);
            GeneratedSmithTests.WalkDeep(game, 0, 0, 26, 7, returning: true);
            Act(game, CreatureAction.caMove, Directions.DtZenith);
            Assert.AreEqual(GlobalVars.Land_Caves, hero.CurrentField.LandID);
            using var home = new SeededEngine(94);
            // Avoid attacking creatures that block the shortest path home.
            GeneratedSmithTests.WalkDeep(game, 1, 2, 61, 8, returning: true);
            Act(game, CreatureAction.caMove, Directions.DtZenith);
            Assert.AreSame(relic, hero.FindItem("KnowledgeHelm"), $"Helm owner after ascent: {relic.Owner}");

            int turn = hero.Turn;
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            hero = game.Player;
            FieldPlay.RequireControl(game);
            Assert.AreEqual(turn, hero.Turn);
            Assert.AreSame(game.GetField(GlobalVars.Layer_Midgard, 4, 4), hero.CurrentField);
            foreach (string sign in new[] { "KnowledgeHelm", "PlatinumAnvil", "Potion_Phasing" }) {
                Assert.AreEqual(1, CountItems(hero, sign));
                Assert.AreSame(hero, hero.FindItem(sign).Owner);
            }
            Assert.IsNull(LostArtifactExitTests.FindArtifact(game, GlobalVars.Land_Crypt, out _));
            if (System.Environment.GetEnvironmentVariable("MIDGARD_CRYPT_RESULT") is string path)
                System.IO.File.WriteAllText(path, $"{recovered} {hero.Turn} {hero.Money} {hero.HPCur} {hero.Satiety}");
            System.Console.WriteLine("Returned from the Crypt with the Knowledge Helm and anvil on turn " + turn);
        }

        private static void RecoverDrop(NWGameSpace game, Item relic)
        {
            var hero = game.Player;
            var field = hero.CurrentField;
            NWCreature carrier = null;
            // The Vampire reaches the helm first. Follow its actual movements
            // and then walk to the dropped item, which may be far from its spawn.
            for (int i = 0; i < 80; i++) {
                Assert.AreSame(field, hero.CurrentField);
                var npc = relic.Owner as NWCreature;
                var target = npc?.Location ?? relic.Location;
                if (npc != null && hero.IsNear(target)) {
                    // The touch melee picker only offers visible targets.
                    if (!game.IsCreatureVisible(npc, field.GetTile(npc.PosX, npc.PosY))) {
                        Act(game, CreatureAction.caWait, 0);
                        continue;
                    }
                    carrier = npc;
                    Act(game, CreatureAction.caAttackMelee,
                        Directions.GetDirByCoords(hero.PosX, hero.PosY, target.X, target.Y));
                } else {
                    if (hero.Location.Equals(target)) break;
                    int dir = FieldPlay.Search(hero.Location, field.Width, field.Height, FieldPlay.Order,
                        (x, y) => hero.CanMove(field, x, y) &&
                            (field.FindCreature(x, y) == null || field.FindCreature(x, y) == npc),
                        (x, y) => x == target.X && y == target.Y ? 0 : -1, out _);
                    Act(game, dir == Directions.DtNone ? CreatureAction.caWait : CreatureAction.caMove, dir);
                }
            }
            Assert.IsNotNull(carrier);
            Assert.AreEqual("Vampire", carrier.Entry.Sign);
            Assert.AreEqual(CreatureState.Dead, carrier.State);
            Assert.AreSame(hero, carrier.LastAttacker);
            Assert.AreSame(field, relic.Owner);
            Collect(hero, relic);
        }
    }
}
