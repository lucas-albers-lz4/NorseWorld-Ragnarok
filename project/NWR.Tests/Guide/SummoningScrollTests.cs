using System;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Creatures.Brain;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using ZRLib.Core;

namespace NWR.Tests.Guide
{
    [TestFixture]
    public class SummoningScrollTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private const string Scroll = "Scroll_Summoning";

        // Chance(93) draws 0..100. Pin the last collapse roll and the
        // first Grey Terror roll, plus Vanaheim as the collapse destination.
        private sealed class Roll(int helper, int chance, int point) : Random(58)
        {
            public override int Next(int maxValue) => maxValue switch {
                5 => helper,
                11 => point,
                101 => chance,
                _ when chance == 92 && maxValue == GlobalVars.dbLayers.Count =>
                    GlobalVars.dbLayers.IndexOf(GlobalVars.Layer_Vanaheim),
                _ => base.Next(maxValue)
            };
        }

        private static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            var game = TravelTests.Load();
            var field = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
            TestWorld.ClearCreatures(field);
            field.FillBackground(PlaceID.pid_Grass);
            field.FillForeground(PlaceID.pid_Undefined);
            game.Player.TransferTo(GlobalVars.Layer_Midgard, 4, 4, 20, 10, StaticData.MapArea, true, false);
            return game;
        }

        private static void Read(NWGameSpace game, int helper, ItemState state, int chance = 93, int point = 9)
        {
            var hero = game.Player;
            var scroll = TestWorld.SpawnItem(hero, Scroll, 1, true);
            scroll.State = state;
            var host = (TestHost)GlobalVars.nwrHost;
            host.Messages.Clear();
            using (new SeededEngine(new Roll(helper, chance, point)))
                game.DoPlayerAction(CreatureAction.caItemUse, scroll.UID);
            Assert.IsNull(hero.FindItem(Scroll));
            CollectionAssert.Contains(host.Messages, BaseLocale.GetStr(RS.rs_ScrollDisappears));
        }

        private static void Message(int id) =>
            CollectionAssert.Contains(((TestHost)GlobalVars.nwrHost).Messages, BaseLocale.GetStr(id));

        [Test]
        public void Summoning_AllFiveReinforcementsActAndPersist()
        {
            using var seed = new SeededEngine(58);
            string[] signs = { "Rashok", "Hreset", "LiKrin", "Elcich", "Bartan" };
            for (int i = 0; i < signs.Length; i++) {
                using var game = Start();
                var hero = game.Player;
                int turn = hero.Turn;
                Read(game, i, (ItemState)(i % 3));
                Assert.AreEqual(turn, hero.Turn);
                Message(RS.rs_YouveGetAReinforcement);
                var helper = (NWCreature)hero.CurrentField.FindCreature(24, 14);
                Assert.IsNotNull(helper);
                Assert.AreEqual(signs[i], helper.Entry.Sign);
                Assert.AreEqual(Alignment.am_Chaotic_Good, helper.Alignment);
                // The Viking regards the summon as an ally. Chaotic creatures
                // roll their own reactions, so this is not a promise of loyalty.
                Assert.AreEqual(Reaction.Ally, hero.GetReaction(helper));
                Assert.IsFalse(helper.Mercenary);
                int id = helper.CLSID;
                Assert.AreEqual(VolatileState.Created, game.GetVolatileState(id));
                game.ProcessGameStep(delayForcedTurn: false);
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.Greater(helper.Turn, 0);
                var where = helper.Location;
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                var resumed = (NWCreature)game.Player.CurrentField.FindCreature(where.X, where.Y);
                Assert.AreEqual(2, game.Player.CurrentField.Creatures.Count);
                Assert.AreEqual(id, resumed.CLSID);
                Assert.AreEqual(Reaction.Ally, game.Player.GetReaction(resumed));
                Assert.AreEqual(VolatileState.Created, game.GetVolatileState(id));
                Assert.IsNull(game.Player.FindItem(Scroll));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        private static void Confuse(Player hero) =>
            hero.AddEffect(EffectID.eid_Confusion, ItemState.is_Normal, EffectAction.ea_Persistent, 5, "");

        [Test]
        public void Confused_GreyTerrorOpposesTheReader()
        {
            using var seed = new SeededEngine(58);
            using var game = Start();
            var hero = game.Player;
            Confuse(hero);
            Read(game, 0, ItemState.is_Normal, 93);
            Message(RS.rs_GarbleWords);
            Message(RS.rs_YourHairStandsOnEnd);
            var terror = (NWCreature)hero.CurrentField.FindCreature(24, 14);
            Assert.AreEqual("GreyTerror", terror.Entry.Sign);
            Assert.IsTrue(terror.IsEnemy(hero));
            Assert.IsTrue(hero.IsEnemy(terror));
            game.ProcessGameStep(delayForcedTurn: false);
            Assert.AreEqual(1, hero.Turn);
        }

        [Test]
        public void Confused_CollapseLeavesSegmentedBodiesOnTheirOriginalField()
        {
            foreach (var sign in new[] { "Snake", "IvyCreeper" }) {
                using var seed = new SeededEngine(58);
                using var game = Start();
                var hero = game.Player;
                var field = hero.CurrentField;
                var body = field.AddCreature(16, 10, game.FindDataEntry(sign).GUID);
                Assert.IsInstanceOf<NWR.Creatures.Specials.SegmentedCreature>(body);
                Assert.AreSame(body, field.FindCreature(16, 10));
                Confuse(hero);
                Read(game, 0, ItemState.is_Normal, 92);
                Message(RS.rs_AlcoRecallCausedACollapse);
                Assert.AreSame(field, body.CurrentField);
                Assert.AreSame(body, field.FindCreature(16, 10));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void Confused_CollapseMovesHumanAndRatButLeavesReaderAndAesir()
        {
            using var seed = new SeededEngine(58);
            using var game = Start();
            var hero = game.Player;
            var field = hero.CurrentField;
            var elsewhere = game.GetField(GlobalVars.Layer_Vanaheim, 0, 0);
            TestWorld.ClearCreatures(elsewhere);
            elsewhere.FillBackground(PlaceID.pid_Grass);
            elsewhere.FillForeground(PlaceID.pid_Undefined);
            var rat = field.AddCreature(16, 10, game.FindDataEntry("Rat").GUID);
            var human = field.AddCreature(17, 10, GlobalVars.cid_Guardsman);
            var thor = TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_Thor);
            Confuse(hero);
            Read(game, 0, ItemState.is_Blessed, 92);
            Message(RS.rs_GarbleWords);
            Message(RS.rs_AlcoRecallCausedACollapse);
            Assert.AreSame(field, hero.CurrentField);
            Assert.AreSame(field, thor.CurrentField);
            Assert.AreSame(elsewhere, rat.CurrentField);
            Assert.AreSame(elsewhere, human.CurrentField);
            Assert.IsNull(field.FindCreature(16, 10));
            Assert.IsNull(field.FindCreature(17, 10));
            Assert.AreSame(rat, elsewhere.FindCreature(rat.PosX, rat.PosY));
            Assert.AreSame(human, elsewhere.FindCreature(human.PosX, human.PosY));
            game.ProcessGameStep(delayForcedTurn: false);
            Assert.AreEqual(1, hero.Turn);
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            Assert.AreEqual(2, game.GetField(GlobalVars.Layer_Vanaheim, 0, 0).Creatures.Count);
            Assert.AreEqual(GlobalVars.Layer_Midgard, game.Player.LayerID);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void Confused_FullDestinationDoesNotOverwriteTheCorner()
        {
            using var seed = new SeededEngine(58);
            using var game = Start();
            var field = game.Player.CurrentField;
            var rat = field.AddCreature(18, 10, game.FindDataEntry("Rat").GUID);
            var full = game.GetField(GlobalVars.Layer_Vanaheim, 0, 0);
            TestWorld.ClearCreatures(full);
            full.FillForeground(PlaceID.pid_WallN);
            full.GetTile(0, 0).Foreground = PlaceID.pid_Undefined;
            full.GetTile(0, 0).Background = PlaceID.pid_Grass;
            var guard = full.AddCreature(0, 0, GlobalVars.cid_Guardsman);
            Confuse(game.Player);
            Read(game, 0, ItemState.is_Normal, 92);
            Message(RS.rs_AlcoRecallCausedACollapse);
            Assert.AreSame(guard, full.FindCreature(0, 0));
            Assert.AreEqual(1, full.Creatures.Count);
            Assert.AreSame(rat, field.FindCreature(18, 10));
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        [Test]
        public void Summoning_InvalidRollsStayNearAndDoNotReplaceTheReader()
        {
            using var seed = new SeededEngine(58);
            foreach (bool terror in new[] { false, true }) {
                using var game = Start();
                var hero = game.Player;
                var field = hero.CurrentField;
                if (terror) {
                    hero.TransferTo(hero.LayerID, hero.Field.X, hero.Field.Y, field.Width - 1,
                        field.Height - 1, StaticData.MapArea, true, false);
                    Confuse(hero);
                }
                // Roll the reader's own cell or beyond the bottom right corner.
                Read(game, 0, ItemState.is_Normal, point: terror ? 10 : 5);
                Assert.AreSame(hero, field.FindCreature(hero.PosX, hero.PosY));
                Assert.AreEqual(2, field.Creatures.Count);
                var other = field.Creatures[1];
                Assert.AreEqual(terror ? "GreyTerror" : "Rashok", other.Entry.Sign);
                Assert.IsTrue(field.IsValid(other.PosX, other.PosY));
                Assert.AreSame(other, field.FindCreature(other.PosX, other.PosY));
                Assert.IsTrue(Math.Abs(other.PosX - hero.PosX) <= 5 && Math.Abs(other.PosY - hero.PosY) <= 5);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void Summoning_NoRoomSpendsTheScrollWithoutClaimingAReinforcement()
        {
            using var seed = new SeededEngine(58);
            using var game = Start();
            var hero = game.Player;
            var field = hero.CurrentField;
            for (int x = 15; x <= 25; x++)
                for (int y = 5; y <= 15; y++)
                    if (x != hero.PosX || y != hero.PosY) field.GetTile(x, y).Foreground = PlaceID.pid_WallN;
            int id = game.FindDataEntry("Rashok").GUID;
            Assert.IsTrue(game.CanCreate(id));
            Read(game, 0, ItemState.is_Normal);
            Message(RS.rs_NothingHappens);
            Assert.AreEqual(1, field.Creatures.Count);
            Assert.IsTrue(game.CanCreate(id));
            game.ProcessGameStep(delayForcedTurn: false);
            Assert.AreEqual(1, hero.Turn);
        }

        [Test]
        public void Confused_CollapsePreservesVillageServicesQuestActorsAndParty()
        {
            using var seed = new SeededEngine(58);
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            using var game = TravelTests.Load();
            var hero = game.Player;
            var village = hero.CurrentField;
            var smithy = village.FindBuilding(22, 12);
            var smith = (NWCreature)smithy.Holder;
            var jarl = game.FindCreature(GlobalVars.cid_Jarl);
            var escort = game.FindCreature(GlobalVars.cid_Guardsman);
            hero.RecruitMercenary(jarl, escort, false);
            hero.AddDebt(smith.Name, 300);
            var eitri = TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_Eitri);
            var arm = eitri.FindItem("DwarvenArm");
            Assert.IsNotNull(arm);
            var thokk = TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_Thokk);
            var other = TestWorld.PlaceCreatureNearPlayer(game, GlobalVars.cid_ShopKeeper);
            Assert.IsFalse(other.IsTrader);
            Assert.IsNull(other.FindHouse());
            Confuse(hero);
            Read(game, 0, ItemState.is_Normal, 92);
            Message(RS.rs_AlcoRecallCausedACollapse);
            foreach (var actor in new[] { hero, smith, jarl, escort, eitri, thokk }) {
                Assert.AreSame(village, actor.CurrentField, actor.Entry.Sign);
                Assert.AreSame(actor, village.FindCreature(actor.PosX, actor.PosY));
            }
            Assert.AreEqual(GlobalVars.Layer_Vanaheim, other.LayerID);
            Assert.AreSame(smith, smithy.Holder);
            Assert.AreEqual(300, hero.GetDebt(smith.Name));
            Assert.AreSame(arm, eitri.FindItem("DwarvenArm"));
            Assert.IsTrue(escort.Mercenary);
            Assert.GreaterOrEqual(((LeaderBrain)hero.Brain).IndexOfMember(escort), 0);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }
    }
}
