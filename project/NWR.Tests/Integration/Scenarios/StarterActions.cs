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
                        case "Woodsman": verify = ShootArrow(game); break;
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
                    Assert.AreEqual(CreatureState.Alive, game.Player.State);
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                Console.WriteLine("OK  {0} action persisted in save/rgame_{1}.*", hero, slot);
            }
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

        private static Action<NWGameSpace> ShootArrow(NWGameSpace game)
        {
            var player = game.Player;
            var arrows = player.FindItem("Arrow");
            Assert.IsNotNull(arrows);
            Assert.IsTrue(arrows.InUse);
            Assert.AreSame(player.PrimaryWeapon, player.FindItem("LongBow"));
            int count = arrows.Count;
            Assert.Greater(count, 1);
            game.DoPlayerAction(CreatureAction.caAttackShoot, Directions.DtEast);
            game.ProcessGameStep();
            Assert.AreEqual(1, player.Turn);
            Assert.AreEqual(count - 1, arrows.Count);
            Assert.IsTrue(arrows.InUse);
            Assert.AreSame(arrows, player.FindItem("Arrow"));
            return loaded => {
                var remaining = loaded.Player.FindItem("Arrow");
                Assert.AreEqual(count - 1, remaining.Count);
                Assert.IsTrue(remaining.InUse);
                Assert.AreSame(loaded.Player.FindItem("LongBow"), loaded.Player.PrimaryWeapon);
                Console.WriteLine("OK  Woodsman fired one arrow, {0} still equipped", remaining.Count);
            };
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

        private static Action<NWGameSpace> SetRecall(Player player)
        {
            Assert.AreEqual(5, player.MPCur);
            Assert.IsNull(player.Memory.Find("RecallPos"));
            player.UseSpell(EffectID.eid_SetRecall, null);
            CheckMarker(player);
            return loaded => CheckMarker(loaded.Player);
        }

        private static void CheckMarker(Player player)
        {
            Assert.AreEqual(4, player.MPCur);
            var marker = (RecallPos)player.Memory.Find("RecallPos");
            Assert.IsNotNull(marker);
            Assert.AreEqual(player.LayerID, marker.Layer);
            Assert.AreEqual(player.Field, marker.Field);
            Assert.AreEqual(player.Location, marker.Pos);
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
