using System;
using System.IO;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using ZRLib.Core;

namespace NWR.Tests.Integration.Scenarios
{
    // Branch from the real SDL start. Slots 0 through 9 belong to the launcher.
    internal static class StarterActions
    {
        public static void Run(string root, string hero)
        {
            using (new SeededEngine(47)) {
                int slot = 10;
                while (Directory.GetFileSystemEntries(Path.Combine(root, "save"), "rgame_" + slot + ".*").Length > 0)
                    slot++;

                Action<NWGameSpace> verify;
                string snapshot;
                using (var game = Load(root, 0)) {
                    var player = game.Player;
                    Assert.AreEqual(hero, player.Entry.Sign);
                    Assert.AreEqual(0, player.Turn);
                    switch (hero) {
                        case "Viking":
                        case "Woodsman": verify = Fight(game); break;
                        case "Blacksmith": verify = Forge(game); break;
                        case "Sage": verify = IdentifyItem(player); break;
                        case "Alchemist": verify = DrinkSpeedPotion(game); break;
                        case "Conjurer": verify = SetRecall(player); break;
                        default: throw new ArgumentException("No starter action for " + hero);
                    }
                    Assert.AreEqual(CreatureState.Alive, player.State);
                    snapshot = PlayerSnapshot.Describe(player);
                    game.SaveGame(slot);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                using (var game = Load(root, slot)) {
                    Assert.AreEqual(snapshot, PlayerSnapshot.Describe(game.Player), "After " + hero + " action");
                    verify(game);
                    if (hero == "Sage" || hero == "Conjurer") TryEmptyWand(game);
                    Assert.AreEqual(CreatureState.Alive, game.Player.State);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                Console.WriteLine("OK  {0} action persisted in save/rgame_{1}.*", hero, slot);
            }
        }

        // Probe a real empty wand after verifying the checkpoint. Don't require
        // new heroes to start with zero charges or save over the original kit.
        private static void TryEmptyWand(NWGameSpace game)
        {
            Player player = game.Player;
            Item wand = null;
            for (int i = 0; i < player.Items.Count; i++) {
                Item item = player.Items[i];
                if (item.Kind != ItemKind.ik_Wand || item.Bonus != 0) continue;
                wand = item;
                if (item.Entry.Sign == "Wand_Wishing") break;
            }
            if (wand == null) return;

            var host = (TestHost)GlobalVars.nwrHost;
            host.Messages.Clear();
            Assert.IsNull(host.PendingInput);
            int turn = player.Turn;
            string sign = wand.Entry.Sign;
            game.DoPlayerAction(CreatureAction.caItemUse, wand.UID);
            game.ProcessGameStep();
            Assert.AreEqual(turn + 1, player.Turn);
            CollectionAssert.Contains(host.Messages, BaseLocale.GetStr(RS.rs_NoCharges));
            Assert.IsNull(host.PendingInput);
            Assert.AreEqual(-1, player.Items.IndexOf(wand));
            Console.WriteLine("OK  Empty starting {0} spent one turn and disappeared without a prompt", sign);
        }

        private static NWGameSpace Load(string root, int slot)
        {
            var game = HarnessBootstrap.Init(root);
            game.LoadGame(slot);
            LogAssert.RequireLogMarkers(HarnessBootstrap.LogPath, "playerLoad(): ok",
                "terrainsLoad(): ok", "journalLoad(): ok");
            return game;
        }

        // Strategy Guide p. 45. Fresh Blacksmiths start with steel but no tools.
        // Supply only the required tools on this isolated test branch.
        private static Action<NWGameSpace> Forge(NWGameSpace game)
        {
            Player player = game.Player;
            Assert.AreEqual(1, player.GetSkill(SkillID.Sk_Ironworking));
            Item ingot = player.FindItem("Ingot");
            Assert.IsNotNull(ingot);
            Assert.AreEqual(MaterialKind.mk_Steel, ingot.Material);
            Assert.AreEqual(3f, ingot.Weight);
            Assert.IsNull(player.FindItem("FlintKnife"));

            foreach (string sign in new[] { "Anvil", "Tongs", "Wand_Fire" }) {
                Assert.IsNull(player.FindItem(sign));
                Assert.IsNotEmpty(player.Craft.CheckSmithyTools(), "missing " + sign);
                Assert.IsNotNull(TestWorld.SpawnItem(player, sign, 1, true), sign);
            }
            Assert.IsEmpty(player.Craft.CheckSmithyTools());
            float weight = player.TotalWeight;
            int itemCount = player.Items.Count;
            Assert.LessOrEqual(weight, player.MaxItemsWeight);

            // Apply the same recipe restrictions as SmithyWindow.UpdateView.
            var knife = (NWR.Database.ItemEntry)game.FindDataEntry("FlintKnife");
            Assert.GreaterOrEqual(GlobalVars.dbWeapon.IndexOf(knife.GUID), 0);
            Assert.IsFalse(knife.Unique || knife.Meta);
            Assert.AreEqual(ingot.Material, knife.Material);
            Assert.Less(knife.Weight, ingot.Weight);
            using (var ingredients = new EntityList<Item>(null)) {
                ingredients.Add(ingot);
                Assert.AreEqual(Craft.RC_Ok, player.Craft.ForgeItem(ingredients, knife.GUID));
                Assert.AreEqual(0, ingredients.Count);
            }
            Assert.AreEqual(-1, player.Items.IndexOf(ingot));

            Action<NWGameSpace> verify = current => {
                Player hero = current.Player;
                Item blade = hero.FindItem("FlintKnife");
                Item remainder = hero.FindItem("Ingot");
                Assert.IsNotNull(blade);
                Assert.IsNotNull(remainder);
                Assert.AreEqual(1, blade.Count);
                Assert.AreEqual(2f, blade.Weight);
                Assert.AreEqual(1f, remainder.Weight);
                Assert.AreEqual(MaterialKind.mk_Steel, blade.Material);
                Assert.AreEqual(MaterialKind.mk_Steel, remainder.Material);
                Assert.AreEqual(itemCount + 1, hero.Items.Count);
                Assert.AreEqual(weight, hero.TotalWeight);
                Assert.IsEmpty(hero.Craft.CheckSmithyTools());
                Assert.AreSame(hero.FindItem("SilverSword"), hero.PrimaryWeapon);
                Assert.IsTrue(hero.FindItem("ScaleMail").InUse);
            };
            verify(game);
            Console.WriteLine("OK  Blacksmith with supplied tools forged a steel knife (2) and retained an ingot (1)");
            return verify;
        }

        private static Action<NWGameSpace> Fight(NWGameSpace game)
        {
            var hero = game.Player;
            bool ranged = hero.Entry.Sign == "Woodsman";
            string weapon = ranged ? "LongBow" : "Mace";
            Assert.AreEqual(weapon, hero.PrimaryWeapon.Entry.Sign);
            int arrows = ranged ? hero.FindItem("Arrow").Count : 0;
            var field = hero.CurrentField;
            // Prefer a two-tile shot. In a crowded village the bow also works up close.
            int dir = Directions.DtNone, x = 0, y = 0;
            for (int distance = ranged ? 2 : 1; distance > 0 && dir == Directions.DtNone; distance--) {
                for (int d = Directions.DtFlatFirst; d <= Directions.DtFlatLast; d++) {
                    int dx = Directions.Data[d].DX, dy = Directions.Data[d].DY;
                    x = hero.PosX + dx;
                    y = hero.PosY + dy;
                    if (!field.IsValid(x, y) || field.IsBarrier(x, y) || field.FindCreature(x, y) != null) continue;
                    x = hero.PosX + distance * dx;
                    y = hero.PosY + distance * dy;
                    if (!field.IsValid(x, y) || field.IsBarrier(x, y) || field.IsTrap(x, y) || !hero.CanMove(field, x, y) ||
                        field.FindCreature(x, y) != null) continue;
                    dir = d;
                    break;
                }
            }
            Assert.AreNotEqual(Directions.DtNone, dir, "no clear attack lane");
            NWCreature rat = game.AddCreatureEx(hero.LayerID, hero.Field.X, hero.Field.Y,
                x, y, game.FindDataEntry("Rat").GUID);
            Assert.IsNotNull(rat);
            Assert.AreSame(rat, field.FindCreature(x, y));
            Assert.IsTrue(rat.IsEnemy(hero));
            int before = hero.Experience;
            // Seed only the strike, independent of village generation and rat placement.
            using (new SeededEngine(52)) {
                game.DoPlayerAction(ranged ? CreatureAction.caAttackShoot : CreatureAction.caAttackMelee, dir);
            }
            Assert.AreEqual(CreatureState.Dead, rat.State);
            Assert.AreSame(hero, rat.LastAttacker);
            Assert.Greater(hero.Experience, before);
            int xp = hero.Experience;
            game.ProcessGameStep();
            Action<NWGameSpace> verify = loaded => {
                var p = loaded.Player;
                Assert.AreEqual(1, p.Turn);
                Assert.AreEqual(xp, p.Experience);
                Assert.AreEqual(CreatureState.Alive, p.State);
                Assert.AreEqual(weapon, p.PrimaryWeapon.Entry.Sign);
                if (ranged) {
                    Assert.AreEqual(arrows - 1, p.FindItem("Arrow").Count);
                    Assert.IsTrue(p.FindItem("Arrow").InUse);
                }
            };
            verify(game);
            Console.WriteLine("OK  {0} killed a hostile rat with {1}, earned {2} XP", hero.Entry.Sign, weapon, xp - before);
            return verify;
        }

        private static Action<NWGameSpace> IdentifyItem(Player player)
        {
            Item scroll = null, target = null;
            for (int i = 0; i < player.Items.Count; i++) {
                Item item = player.Items[i];
                if (item.Entry.Sign == "Scroll_Identification" && item.Identified) scroll = item;
                if (!item.Identified && item.Entry.Sign != "Scroll_Identification") target = item;
            }
            Assert.IsNotNull(scroll, "starting identification scroll");
            Assert.IsNotNull(target, "unidentified starting item");
            var ext = new EffectExt();
            ext.SetParam(EffectParams.ep_Item, target);
            player.UseItem(scroll, ext);
            Assert.AreEqual(-1, player.Items.IndexOf(scroll));
            Assert.IsTrue(target.Identified);
            Assert.IsNotNull(player.Memory.Find(target.Entry.Sign));
            int index = player.Items.IndexOf(target);
            string sign = target.Entry.Sign;
            int refs = ((Knowledge)player.Memory.Find(sign)).RefsCount;
            return loaded => {
                var saved = loaded.Player.Items[index];
                Assert.AreEqual(sign, saved.Entry.Sign);
                Assert.IsTrue(saved.Identified);
                var knowledge = (Knowledge)loaded.Player.Memory.Find(sign);
                Assert.IsNotNull(knowledge);
                Assert.AreEqual(saved.CLSID, knowledge.ID);
                Assert.AreEqual(refs, knowledge.RefsCount);
                Console.WriteLine("OK  Sage identified {0} and retained the knowledge", sign);
            };
        }

        public static void PrepareMana(string root, int slot)
        {
            Assert.That(slot, Is.InRange(1, 8));
            Assert.IsEmpty(Directory.GetFileSystemEntries(Path.Combine(root, "save"), "rgame_" + slot + ".*"));
            using (var game = Load(root, 9)) {
                var player = game.Player;
                Assert.AreEqual("Conjurer", player.Entry.Sign);
                Assert.AreEqual(0, player.MPCur);
                Item potion = TestWorld.SpawnItem(player, "Potion_RestoreMagic", 1, true);
                Assert.IsNotNull(potion);
                potion.State = ItemState.is_Normal;
                game.SaveGame(slot);
            }
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static Action<NWGameSpace> SetRecall(Player player)
        {
            Assert.AreEqual(1, player.GetSkill(SkillID.Sk_Spellcasting));
            Assert.AreEqual(5, player.MPCur);
            Assert.IsNull(player.Memory.Find("RecallPos"));
            var layer = player.LayerID;
            var field = player.Field;
            var origin = player.Location;
            Action<Player> check = hero => {
                Assert.AreEqual(5, hero.MPMax);
                Assert.AreEqual(4, hero.MPCur);
                var marker = (RecallPos)hero.Memory.Find("RecallPos");
                Assert.IsNotNull(marker);
                Assert.AreEqual(layer, marker.Layer);
                Assert.AreEqual(field, marker.Field);
                Assert.AreEqual(origin, marker.Pos);
            };

            NWGameSpace game = player.Space;
            game.DoPlayerAction(CreatureAction.caSpellUse, (int)EffectID.eid_SetRecall);
            game.ProcessGameStep();
            Assert.AreEqual(1, player.Turn);
            check(player);

            // Measure passive recovery (#91) with the original kit in a
            // randomly generated village. Keep player and terrain turns active
            // while suspending NPC turns during the waits.
            bool freeze = GlobalVars.Debug_Freeze;
            try {
                GlobalVars.Debug_Freeze = true;
                for (int waited = 1; waited <= 100; waited++) {
                    // A lethal hit replaces Turn with a corpse timer. Report the
                    // combat interruption before testing further mana recovery.
                    int turn = player.Turn;
                    TestWorld.RunTurns(game, 1);
                    FieldPlay.RequireSurvival(player, turn);
                    Assert.AreEqual(turn + 1, player.Turn, "Wait " + waited);
                    Assert.AreEqual(4, player.MPCur, "MP after wait " + waited);
                }
            } finally {
                GlobalVars.Debug_Freeze = freeze;
            }
            Assert.AreEqual(101, player.Turn);
            return loaded => {
                check(loaded.Player);
                Console.WriteLine("OK  Conjurer kept four MP and the original marker after 100 waits with NPCs frozen and reload");
            };
        }

        private static Action<NWGameSpace> DrinkSpeedPotion(NWGameSpace game)
        {
            Player player = game.Player;
            var potion = player.FindItem("Potion_Speed");
            Assert.IsNotNull(potion);
            const EffectID id = EffectID.eid_Speedup;
            Assert.IsNull(player.Effects.FindEffectByID(id));
            int speed = player.Speed;
            player.UseItem(potion, null);
            Assert.AreEqual(-1, player.Items.IndexOf(potion));
            var effect = player.Effects.FindEffectByID(id);
            Assert.IsNotNull(effect);
            Assert.Greater(effect.Magnitude, 0);
            Assert.AreEqual(speed + effect.Magnitude, player.Speed);
            int duration = effect.Duration;
            Assert.Greater(duration, 1);
            Assert.LessOrEqual(duration, 100);
            int magnitude = effect.Magnitude;
            return loaded => {
                var saved = loaded.Player;
                var restored = saved.Effects.FindEffectByID(id);
                Assert.IsNotNull(restored, "speed effect lost on reload");
                Assert.AreEqual(duration, restored.Duration);
                Assert.AreEqual(magnitude, restored.Magnitude);
                Assert.AreEqual(speed + magnitude, saved.Speed);
                // Magnitude decays during the effect. Check the timer independently.
                TestWorld.RunTurns(loaded, duration - 1);
                Assert.AreSame(restored, saved.Effects.FindEffectByID(id));
                Assert.AreEqual(1, restored.Duration);
                TestWorld.RunTurns(loaded, 1);
                Assert.IsNull(saved.Effects.FindEffectByID(id));
                Assert.AreEqual(speed, saved.Speed);
                Console.WriteLine("OK  Alchemist speed returned to {0} after {1} waits", speed, duration);
            };
        }
    }
}
