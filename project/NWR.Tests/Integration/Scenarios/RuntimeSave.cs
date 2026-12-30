using System;
using System.IO;
using BSLib;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Database;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Guide;
using NWR.Tests.Quests;
using NWR.Universe;
using ZRLib.Core;

namespace NWR.Tests.Integration.Scenarios
{
    // Each step starts in a new process. Slot 8 is the captured input, slot 9 the continuation.
    internal static class RuntimeSave
    {
        // The legacy slot has no prefix table. Supply one fixed mapping before
        // play instead of comparing two independent startup shuffles.
        private static void SetPrefixes(System.Collections.Generic.IEnumerable<int> ids, int prefix)
        {
            foreach (int id in ids) ((ItemEntry)GlobalVars.nwrDB.GetEntry(id)).Prefix = prefix++;
        }

        private static void PrepareNames()
        {
            SetPrefixes(GlobalVars.dbWands, RS.rs_WandPrefixes_First);
            SetPrefixes(GlobalVars.dbRings, RS.rs_RingPrefixes_First);
            SetPrefixes(GlobalVars.dbPotions, RS.rs_PotionPrefixes_First);
            SetPrefixes(GlobalVars.dbScrolls, RS.rs_ScrollPrefixes_First);
        }

        // The pinned BSLib generator uses Next(range). Delegate each actual
        // draw once, without consuming extra values for the trace.
        private sealed class RouteRandom : Random
        {
            private readonly Random source = new Random(69);

            public override int Next(int range)
            {
                int value = source.Next(range);
                Console.WriteLine("draw {0} {1}", range, value);
                return value;
            }
        }

        private static void Route(string root)
        {
            SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", 8);
            FieldPlay.AfterAction = hero => Console.WriteLine("action " + PlayerSnapshot.Describe(hero));
            try {
                int last = TravelTests.ForestRoute("Viking", 8, shop: true,
                    random: new RouteRandom(), prepareNames: PrepareNames);
                Assert.AreEqual(12, last);
            } finally {
                FieldPlay.AfterAction = null;
            }
        }

        public static void Run(string root, string scenario, string step)
        {
            bool capture = step == "capture", resume = step == "resume";
            if (!capture && !resume && step != "reopen") throw new ArgumentException(step);
            string saves = Path.Combine(root, "save");
            if (capture && Directory.Exists(saves)) throw new IOException("Capture requires a fresh session");
            if (capture && scenario == "route") {
                Route(root);
                return;
            }
            if (resume && Directory.GetFiles(saves, "rgame_9.*").Length != 0)
                throw new IOException("Continuation slot in use");

            using (new SeededEngine(69)) {
                if (capture && scenario == "credit") {
                    ShopTests.StageCredit(PrepareNames);
                    return;
                }
                if (capture && scenario == "pack") SaveLoadScenarios.CopyFixtureToSlot(root, "slot8", 8);
                using (var game = capture && scenario == "roof" ? DisruptionHornTests.Start()
                                                                : TravelTests.Load(step == "reopen" ? 9 : 8)) {
                    if (capture) PrepareNames();
                    switch (scenario) {
                        case "roof": Roof(game, capture, resume); break;
                        case "pack": Pack(game, capture, resume); break;
                        case "credit": Credit(game, resume); break;
                        default: throw new ArgumentException(scenario);
                    }
                    if (capture || resume) game.SaveGame(capture ? 8 : 9);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                    Trace(game);
                    // Sample only after the last action, so tracing never changes gameplay.
                    Console.WriteLine("next draw {0}", RandomHelper.GetRandom(1000000));
                }
            }
        }

        private static void Trace(NWGameSpace game)
        {
            var p = game.Player;
            Console.WriteLine("turn {0} pos {1},{2} HP {3} MP {4} XP {5} items {6} effects {7} map effects {8}",
                p.Turn, p.PosX, p.PosY, p.HPCur, p.MPCur, p.Experience, p.Items.Count,
                p.Effects.Count, p.CurrentField.Effects.Count);
        }

        private static void Credit(NWGameSpace game, bool resume)
        {
            var hero = game.Player;
            if (resume) {
                ShopTests.CheckSmithyCredit(hero, 22, false, false);
                using (new SeededEngine(0)) VillageShop.Equip(game, hero.FindItem("IronShield"), true);
                ShopTests.CheckSmithyCredit(hero, 22, true, false);
                var seller = ShopTests.Merchant(hero);
                hero.PayDebt(seller);
                seller.FindHouse().SwitchDoors(DoorState.Opened); // Simulate inventory refresh.
            }
            ShopTests.CheckSmithyCredit(hero, 22, true, true, paid: true);
        }

        private static void Pack(NWGameSpace game, bool capture, bool resume)
        {
            var p = game.Player;
            if (capture) {
                // Only RedBag restores child ownership. Stage the nesting directly.
                Item outer;
                using (new SeededEngine(43)) outer = TestWorld.SpawnItem(p, "RedBag", 1, true);
                TestWorld.SpawnItemInContainer(outer, "RedBag", 1);
                TestWorld.SpawnItemInContainer((Item)outer.Contents[0], "Torch", 1);
                p.AddEffect(EffectID.eid_Invulnerable, ItemState.is_Normal, EffectAction.ea_Persistent, 3, "");
            }
            int matches = 0;
            for (int i = 0; i < p.Items.Count; i++) {
                var outer = p.Items[i];
                if (outer.Entry.Sign != "RedBag" || outer.Contents.Count != 1) continue;
                var inner = (Item)outer.Contents[0];
                if (inner.Entry.Sign != "RedBag") continue;
                Assert.AreSame(outer, inner.Owner);
                Assert.AreEqual(1, inner.Contents.Count);
                var torch = (Item)inner.Contents[0];
                Assert.AreSame(inner, torch.Owner);
                Assert.AreEqual("Torch", torch.Entry.Sign);
                Assert.AreEqual(1, torch.Count);
                matches++;
            }
            Assert.AreEqual(1, matches);
            for (int n = capture || resume ? 3 : 0; n >= 0; n--) {
                var effect = p.Effects.FindEffectByID(EffectID.eid_Invulnerable);
                if (n == 0) Assert.IsNull(effect);
                else Assert.AreEqual(n, effect.Duration);
                if (!resume || n == 0) break;
                Trace(game);
                TestWorld.RunTurns(game, 1);
            }
        }

        private static void Roof(NWGameSpace game, bool capture, bool resume)
        {
            var field = capture ? DisruptionHornTests.Chamber(game) : game.Player.CurrentField;
            if (capture) {
                DisruptionHornTests.Sound(game);
                DisruptionHornTests.Sound(game);
                EffectsFactory.e_WaterTrap(EffectID.eid_WaterTrap, game.Player, null,
                    ItemState.is_Normal, InvokeMode.im_Use, null);
            }
            if (capture || resume) {
                var room = game.Player.FindDungeonRoom();
                Assert.IsNotNull(room);
                Assert.AreEqual(3, field.Effects.Count);
                var timers = new int[2];
                for (int i = 0; i < 2; i++) {
                    var effect = (MapEffect)field.Effects[i];
                    Assert.AreEqual((int)EffectID.eid_CrushRoof, effect.CLSID);
                    Assert.AreSame(room, effect.Ext.GetParam(EffectParams.ep_DunRoom));
                    timers[i] = effect.Duration;
                    Assert.Greater(timers[i], 0);
                }
                Console.WriteLine("roof {0} {1}", timers[0], timers[1]);
                DisruptionHornTests.CheckFlood(field.Effects[2], room, 20);
                if (capture) return;
                for (int tick = 1; tick <= 20; tick++) {
                    if (tick == 1) QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtSouth);
                    else TestWorld.RunTurns(game, 1);
                    Trace(game);
                    if (tick < 20) {
                        int left = Array.FindAll(timers, t => t > tick).Length;
                        Assert.AreEqual(left + 1, field.Effects.Count);
                        DisruptionHornTests.CheckFlood(field.Effects[left], room, 20 - tick);
                    }
                }
            }
            Assert.AreEqual(CreatureState.Alive, game.Player.State);
            Assert.AreEqual(0, field.Effects.Count);
            DisruptionHornTests.CheckDoor(field);
        }
    }
}
