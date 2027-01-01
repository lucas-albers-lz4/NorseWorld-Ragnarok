using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Creatures.Brain;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Universe;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class AllianceScrollTests
    {
        private const string Scroll = "Scroll_Alliance";

        private static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", SaveLoadScenarios.TestSlot);
            var game = TravelTests.Load();
            var field = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
            field.Creatures.Clear();
            field.Items.Clear();
            field.FillBackground(PlaceID.pid_Grass);
            field.FillForeground(PlaceID.pid_Undefined);
            game.Player.TransferTo(GlobalVars.Layer_Midgard, 4, 4, 10, 10, StaticData.MapArea, true, false);
            Assert.AreEqual(Alignment.am_Neutral_Good, game.Player.Alignment);
            return game;
        }

        private static void Read(NWGameSpace game, ItemState state)
        {
            var hero = game.Player;
            var scroll = TestWorld.SpawnItem(hero, Scroll, 1, true);
            scroll.State = state;
            var messages = ((TestHost)GlobalVars.nwrHost).Messages;
            messages.Clear();
            game.DoPlayerAction(CreatureAction.caItemUse, scroll.UID);
            Assert.IsNull(hero.FindItem(Scroll));
            Assert.AreEqual(TurnState.Done, game.TurnState);
            Assert.AreEqual(hero.Confused, messages.Contains(BaseLocale.GetStr(RS.rs_GarbleWords)));
            Assert.AreEqual(state != ItemState.is_Cursed, messages.Contains(BaseLocale.GetStr(RS.rs_CeasesAggression)));
            Assert.AreEqual(Alignment.am_Neutral_Good, hero.Alignment);
        }

        [Test]
        public void NormalAndBlessed_GiantFightsItsFormerAllyWithoutJoiningTheParty()
        {
            foreach (var state in new[] { ItemState.is_Normal, ItemState.is_Blessed }) {
                using var seed = new SeededEngine(58);
                using var game = Start();
                var hero = game.Player;
                var field = hero.CurrentField;
                var giant = field.AddCreature(11, 10, game.FindDataEntry("HillGiant").GUID);
                var foe = field.AddCreature(12, 10, game.FindDataEntry("LowerDwarf").GUID);
                Assert.IsTrue(giant.IsEnemy(hero));
                Assert.AreEqual(Reaction.Ally, giant.GetReaction(foe));
                // Isolate the giant's own attack choice. Keep its victim alive for inspection.
                foe.AddEffect(EffectID.eid_Paralysis, ItemState.is_Normal, EffectAction.ea_Persistent, 10, "");
                int hp = foe.HPCur, readerHp = hero.HPCur;
                Read(game, state);
                Assert.AreEqual(Reaction.Ally, giant.GetReaction(hero));
                Assert.AreEqual(Reaction.Hostile, giant.GetReaction(foe));
                Assert.IsTrue(foe.IsEnemy(hero));
                Assert.AreSame(foe, giant.FindEnemy());
                game.ProcessGameStep();
                Assert.AreEqual(1, hero.Turn);
                Assert.AreEqual(readerHp, hero.HPCur);
                Assert.Less(foe.HPCur, hp);
                Assert.AreEqual(CreatureState.Alive, foe.State);
                Assert.IsFalse(giant.Mercenary);
                Assert.AreEqual(1, ((LeaderBrain)hero.Brain).Members.Count);
                game.SaveGame(9);
                game.LoadGame(9);
                hero = game.Player;
                giant = (NWCreature)hero.CurrentField.FindCreature(11, 10);
                Assert.AreEqual("HillGiant", giant.Entry.Sign);
                Assert.AreEqual(Reaction.Ally, giant.GetReaction(hero));
                Assert.IsFalse(giant.Mercenary);
                Assert.AreEqual(1, ((LeaderBrain)hero.Brain).Members.Count);
                Assert.IsNull(hero.FindItem(Scroll));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void AllStates_WithAndWithoutConfusionCompareDiagonalNeighborsAndImmuneRaces()
        {
            foreach (var state in new[] { ItemState.is_Normal, ItemState.is_Blessed, ItemState.is_Cursed })
            foreach (bool confused in new[] { false, true }) {
                using var seed = new SeededEngine(58);
                using var game = Start();
                var hero = game.Player;
                var field = hero.CurrentField;
                var rat = field.AddCreature(9, 9, game.FindDataEntry("Rat").GUID);
                var dwarf = field.AddCreature(11, 11, game.FindDataEntry("Dwarf").GUID);
                field.AddCreature(12, 10, game.FindDataEntry("Dwarf").GUID);
                Assert.IsTrue(rat.IsEnemy(hero));
                Assert.AreEqual(Reaction.Ally, dwarf.GetReaction(hero));
                void Move(string sign, int x, int y)
                {
                    var actor = game.FindCreature(game.FindDataEntry(sign).GUID);
                    actor.TransferTo(hero.LayerID, 4, 4, x, y, StaticData.MapArea, true, false);
                }
                Move("Odin", 10, 9);
                field.AddCreature(9, 10, game.FindDataEntry("Loki").GUID);
                Move("Hela", 11, 10);
                // Keep these gods and creatures on their tiles through the turn and reload.
                hero.AddEffect(EffectID.eid_TimeStop, ItemState.is_Normal, EffectAction.ea_Persistent, 3, "");
                if (confused) hero.AddEffect(EffectID.eid_Confusion, ItemState.is_Normal, EffectAction.ea_Persistent, 3, "");
                Assert.AreEqual(confused, hero.Confused);
                Read(game, state);
                void Check()
                {
                    var near = state == ItemState.is_Cursed ? Reaction.Hostile : Reaction.Ally;
                    NWCreature At(int x, int y) => (NWCreature)hero.CurrentField.FindCreature(x, y);
                    Assert.AreEqual(near, At(9, 9).GetReaction(hero));
                    Assert.AreEqual(near, At(11, 11).GetReaction(hero));
                    Assert.AreEqual(Reaction.Ally, At(12, 10).GetReaction(hero));
                    Assert.AreEqual(Alignment.am_Lawful_Good, At(10, 9).Alignment);
                    Assert.AreEqual(Alignment.am_Lawful_Evil, At(9, 10).Alignment);
                    Assert.AreEqual(Alignment.am_Lawful_Evil, At(11, 10).Alignment);
                }
                Check();
                game.ProcessGameStep();
                Assert.AreEqual(1, hero.Turn);
                game.SaveGame(9);
                game.LoadGame(9);
                hero = game.Player;
                Check();
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
