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
    // SCROLL-01, strategy guide pp. 27–29. Read an identified scroll through
    // the action loop, then answer the actual prompt in a private village save.
    [TestFixture]
    public class ExtinctionTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;
        private static TestHost Host => (TestHost)GlobalVars.nwrHost;

        private static NWGameSpace Start(bool fresh = true)
        {
            if (fresh) SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            var game = HarnessBootstrap.Init(Root);
            game.LoadGame(Slot);
            return game;
        }

        private static void UseScroll(NWGameSpace game)
        {
            var hero = game.Player;
            int turn = hero.Turn;
            var scroll = TestWorld.SpawnItem(hero, "Scroll_Extinction", 1, true);
            Assert.IsNotNull(scroll);
            scroll.State = ItemState.is_Normal;
            Assert.IsNull(Host.PendingInput);
            Host.Messages.Clear();
            game.DoPlayerAction(CreatureAction.caItemUse, scroll.UID);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, hero.Turn);
            Assert.AreEqual(CreatureState.Alive, hero.State);
            Assert.IsNull(hero.FindItem("Scroll_Extinction"));
        }

        private static void Read(NWGameSpace game, string sign)
        {
            UseScroll(game);
            Assert.IsNotNull(Host.PendingInput);
            Host.Answer(game.FindDataEntry(sign).Name);
            Assert.IsNull(Host.PendingInput);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static NWField Remote(NWGameSpace game) =>
            game.GetField(GlobalVars.Layer_Svartalfheim2, 0, 2);

        private static void CheckExtinction(NWGameSpace game, int morality)
        {
            var hero = game.Player;
            var field = hero.CurrentField;
            int rat = game.FindDataEntry("Rat").GUID;
            Assert.AreEqual(CreatureState.Alive, hero.State);
            Assert.AreEqual(1, hero.Turn);
            Assert.AreEqual(morality - 15, hero.Morality);
            Assert.IsNull(hero.FindItem("Scroll_Extinction"));
            Assert.AreEqual(VolatileState.Extincted, game.GetVolatileState(rat));
            Assert.IsNull(game.FindCreature(rat));
            Assert.IsNull(Remote(game).FindCreature(10, 10));
            Assert.IsNull(Remote(game).FindCreature(11, 10));
            var dropped = (Item)Remote(game).Items.FindByCLSID(game.FindDataEntry("Mace").GUID);
            Assert.IsNotNull(dropped);
            Assert.AreEqual(10, dropped.PosX);
            Assert.AreEqual(10, dropped.PosY);
            Assert.IsNotNull(game.FindCreature(GlobalVars.cid_Odin));
            // Force the random generator to draw the extinct species every time.
            CollectionAssert.Contains(field.ValidCreatures, rat);
            field.ValidCreatures.Clear();
            field.ValidCreatures.Add(rat);
            Assert.IsFalse(game.CanCreate(rat));
            Assert.IsFalse(UniverseBuilder.Gen_Creature(field, -1, -1, -1, false));
            Assert.IsNull(game.FindCreature(rat));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void Rat_RemovesLocalAndRemoteCreaturesAndBlocksGenerationThroughReload()
        {
            using (new SeededEngine(58)) {
                int morality;
                using (var game = Start()) {
                    var hero = game.Player;
                    morality = hero.Morality;
                    int rat = game.FindDataEntry("Rat").GUID;
                    var field = hero.CurrentField;
                    CollectionAssert.Contains(field.ValidCreatures, rat);
                    field.ValidCreatures.Clear();
                    field.ValidCreatures.Add(rat);
                    Assert.IsTrue(UniverseBuilder.Gen_Creature(field, -1, -1, -1, false));
                    Assert.IsNotNull(field.Creatures.FindByCLSID(rat));
                    var other = Remote(game);
                    other.Items.Clear(); // Isolate the mace dropped by the first rat.
                    for (int x = 10; x <= 11; x++) {
                        Assert.IsNull(other.FindCreature(x, 10));
                        other.GetTile(x, 10).Background = PlaceID.pid_Floor;
                        other.GetTile(x, 10).Foreground = PlaceID.pid_Undefined;
                        var remoteRat = other.AddCreature(x, 10, rat);
                        Assert.AreSame(remoteRat, other.FindCreature(x, 10));
                        if (x == 10) Item.GenItem(remoteRat, game.FindDataEntry("Mace").GUID, 1, true);
                    }
                    Read(game, "Rat");
                    CollectionAssert.Contains(Host.Messages, BaseLocale.GetStr(RS.rs_MoraleLowered));
                    CheckExtinction(game, morality);
                    game.SaveGame(Slot);
                }
                using (var game = Start(false)) {
                    CheckExtinction(game, morality);
                    // A confused reading restores the only extinct species. The
                    // same restricted generator should now be able to place it.
                    var hero = game.Player;
                    int rat = game.FindDataEntry("Rat").GUID;
                    TestWorld.ApplyEffect(hero, EffectID.eid_Confusion);
                    Assert.IsTrue(hero.Confused);
                    UseScroll(game);
                    Assert.IsNull(Host.PendingInput);
                    CollectionAssert.Contains(Host.Messages, BaseLocale.GetStr(RS.rs_YouAccidentallyCreateRace));
                    Assert.AreEqual(VolatileState.None, game.GetVolatileState(rat));
                    Assert.AreEqual(morality - 15, hero.Morality);
                    Assert.IsTrue(UniverseBuilder.Gen_Creature(hero.CurrentField, -1, -1, -1, false));
                    Assert.IsNotNull(hero.CurrentField.Creatures.FindByCLSID(rat));
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void ConfusedReading_NoExtinctSpeciesSpendsScrollWithoutCreatingOneOrLoggingAnError()
        {
            using (new SeededEngine(58))
            using (var game = Start()) {
                var hero = game.Player;
                int morality = hero.Morality;
                TestWorld.ApplyEffect(hero, EffectID.eid_Confusion);
                Assert.IsTrue(hero.Confused);
                UseScroll(game);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                Assert.IsNull(Host.PendingInput);
                Assert.AreEqual(morality, hero.Morality);
                CollectionAssert.DoesNotContain(Host.Messages, BaseLocale.GetStr(RS.rs_YouAccidentallyCreateRace));
                Assert.AreEqual(-1, game.RndExtincted);
            }
        }

        [Test]
        public void ProtectedOdin_ConsumesScrollButPreservesGodAndMoralityAfterReload()
        {
            using (new SeededEngine(58)) {
                int morality;
                using (var game = Start()) {
                    morality = game.Player.Morality;
                    var odin = game.FindCreature(GlobalVars.cid_Odin);
                    Assert.IsNotNull(odin);
                    Assert.IsFalse(odin.Entry.Extinctable);
                    Read(game, "Odin");
                    CollectionAssert.Contains(Host.Messages, BaseLocale.GetStr(RS.rs_RaceUndestroyable));
                    Assert.AreSame(odin, game.FindCreature(GlobalVars.cid_Odin));
                    Assert.AreEqual(morality, game.Player.Morality);
                    game.SaveGame(Slot);
                }
                using (var game = Start(false)) {
                    Assert.AreEqual(CreatureState.Alive, game.Player.State);
                    Assert.AreEqual(1, game.Player.Turn);
                    Assert.IsNull(game.Player.FindItem("Scroll_Extinction"));
                    Assert.AreEqual(morality, game.Player.Morality);
                    Assert.AreEqual(CreatureState.Alive, game.FindCreature(GlobalVars.cid_Odin).State);
                    Assert.AreEqual(VolatileState.Created, game.GetVolatileState(GlobalVars.cid_Odin));
                    Assert.IsTrue(game.CanCreate(game.FindDataEntry("Rat").GUID));
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void Viking_OwnHumanRaceKillsReaderWithoutMarkingSpeciesExtinct()
        {
            using (new SeededEngine(58))
            using (var game = Start()) {
                var hero = game.Player;
                Assert.AreEqual("Viking", hero.Entry.Sign);
                Assert.IsFalse(hero.Entry.Extinctable);
                Read(game, "Viking");
                Assert.AreEqual(CreatureState.Dead, hero.State);
                CollectionAssert.Contains(Host.Messages, BaseLocale.GetStr(RS.rs_HumanRaceDestroyed));
                CollectionAssert.Contains(Host.Messages, BaseLocale.GetStr(RS.rs_DestroyedHisRace));
                Assert.AreEqual(VolatileState.None, game.GetVolatileState(hero.CLSID));
            }
        }
    }
}
