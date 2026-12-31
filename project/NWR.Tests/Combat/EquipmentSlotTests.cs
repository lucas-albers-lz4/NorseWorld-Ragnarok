using System;
using System.IO;
using NUnit.Framework;
using NWR.Creatures;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;
using ZRLib.Core;

namespace NWR.Tests.Combat
{
    [TestFixture]
    public class EquipmentSlotTests
    {
        private const int Slot = SaveLoadScenarios.TestSlot;
        private static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

        private static NWGameSpace Start()
        {
            var game = HarnessBootstrap.Init(Root);
            SaveLoadScenarios.CopyFixtureToSlot(Root, "slot8", Slot);
            game.LoadGame(Slot);
            return game;
        }

        private static Item Supply(Player player, string sign)
        {
            Item item = TestWorld.SpawnItem(player, sign, 1, true);
            Assert.IsNotNull(item, sign);
            item.State = ItemState.is_Normal;
            return item;
        }

        private static NWGameSpace Reload(NWGameSpace game)
        {
            game.SaveGame(Slot);
            game.Dispose();
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            game = HarnessBootstrap.Init(Root);
            game.LoadGame(Slot);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            return game;
        }

        // Reload reattaches worn effects after the saved Second Life, even if drunk last.
        [Test]
        public void Draining_LowHPKeepsSecondLifeUntilLethalDamage()
        {
            CheckDraining(drinkFirst: false, reload: false, rings: 1);
            CheckDraining(drinkFirst: false, reload: true, rings: 1);
            CheckDraining(drinkFirst: true, reload: false, rings: 1);
            CheckDraining(drinkFirst: true, reload: true, rings: 1);
            CheckDraining(drinkFirst: true, reload: true, rings: 2);
        }

        private static void CheckDraining(bool drinkFirst, bool reload, int rings)
        {
            using (new SeededEngine(69))
            using (var game = Start()) {
                var hero = game.Player;
                hero.Strength = 8;
                hero.Satiety = 1000;
                hero.AddEffect(EffectID.eid_Invisibility, ItemState.is_Normal, EffectAction.ea_Persistent, 3, "");
                var potion = Supply(hero, "Potion_SecondLife");
                if (drinkFirst) hero.UseItem(potion, null);
                for (int i = 0; i < rings; i++) hero.WearItem(Supply(hero, "Ring_Draining"));
                if (!drinkFirst) hero.UseItem(potion, null);
                hero.HPCur = 1;
                if (reload) {
                    game.SaveGame(Slot);
                    game.LoadGame(Slot);
                    hero = game.Player;
                }

                Assert.AreEqual(1, hero.HPCur);
                Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Immortal));
                int worn = 0;
                for (int i = 0; i < hero.Items.Count; i++) {
                    var item = hero.Items[i];
                    if (item.Entry.Sign == "Ring_Draining" && item.InUse) worn++;
                }
                Assert.AreEqual(rings, worn);
                var messages = ((TestHost)GlobalVars.nwrHost).Messages;
                messages.Clear();
                hero.DoTurn();
                Assert.AreEqual(CreatureState.Alive, hero.State);
                Assert.AreEqual(1, hero.HPCur);
                Assert.AreEqual(30 - rings, hero.HPMax_Renamed);
                Assert.AreEqual(2, hero.Effects.FindEffectByID(EffectID.eid_Invisibility).Duration);
                Assert.IsNotNull(hero.Effects.FindEffectByID(EffectID.eid_Immortal));
                CollectionAssert.DoesNotContain(messages, BaseLocale.GetStr(RS.rs_SecondLife));

                hero.ApplyDamage(1, DamageKind.Physical, null, "");
                CollectionAssert.Contains(messages, BaseLocale.GetStr(RS.rs_SecondLife));
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Immortal));
                Assert.AreEqual(CreatureState.Alive, hero.State);
                Assert.AreEqual(1, hero.HPCur);
                // The second drain tick that lowers capacity still cannot kill at 1 HP.
                for (int i = 0; i < 5; i++) hero.DoTurn();
                Assert.AreEqual(CreatureState.Alive, hero.State);
                Assert.AreEqual(1, hero.HPCur);
                Assert.AreEqual(30 - 2 * rings, hero.HPMax_Renamed);
                hero.Strength = 20;
                hero.HPCur = hero.HPMax_Renamed - 1;
                hero.DoTurn();
                Assert.AreEqual(30 - 2 * rings, hero.HPCur, "Natural recovery must respect the cap");
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void FatalPoison_DroppingBothRingsDoesNotRepeatOrRunRemovedEffects()
        {
            using (new SeededEngine(69))
            using (var game = Start()) {
                var hero = game.Player;
                hero.Satiety = 1000;
                hero.WearItem(Supply(hero, "Ring_Famine"));
                hero.WearItem(Supply(hero, "Ring_Draining"));
                hero.AddEffect(EffectID.eid_Poisoned, ItemState.is_Normal, EffectAction.ea_EachTurn, 1, "");
                hero.AddEffect(EffectID.eid_Confusion, ItemState.is_Normal, EffectAction.ea_Persistent, 4, "");
                hero.HPCur = 1;

                // Confusion ticks first. Fatal poison drops both rings before either can act.
                var messages = ((TestHost)GlobalVars.nwrHost).Messages;
                messages.Clear();
                hero.Effects.Execute();
                CollectionAssert.Contains(messages, BaseLocale.GetStr(RS.rs_VenomReachesYourHeart));
                CollectionAssert.DoesNotContain(messages, BaseLocale.GetStr(RS.rs_DrainingWarning));
                Assert.AreEqual(CreatureState.Dead, hero.State);
                Assert.AreEqual(3, hero.Effects.FindEffectByID(EffectID.eid_Confusion).Duration);
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Famine));
                Assert.IsNull(hero.Effects.FindEffectByID(EffectID.eid_Draining));
                Assert.AreEqual(1000, hero.Satiety);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        // FOE-11. Compare the described wooden club with an explicit wood tag.
        // No stock weapon has mk_Wood. Only the private test catalog is changed.
        [Test]
        public void Ruxicon_ContactLeavesWornAndBaggedKitsIntactAcrossSwapAndReload()
        {
            foreach (var material in new[] { MaterialKind.mk_None, MaterialKind.mk_Wood })
            using (new SeededEngine(11))
            using (var game = Start()) {
                var hero = game.Player;
                var foe = PlaceRuxicon(game, 1);
                var mace = hero.PrimaryWeapon.Entry;
                Assert.AreEqual("Mace", mace.Sign);
                Assert.AreEqual(MaterialKind.mk_None, mace.Material);
                try {
                    mace.Material = material;
                    var bag = Supply(hero, "RedBag");
                    Supply(hero, "Shield_1");
                    foreach (string sign in ContactKit) {
                        var worn = hero.FindItem(sign);
                        hero.RemoveItem(worn);
                        worn.State = ItemState.is_Normal;
                        worn.Bonus = 1;
                        hero.WearItem(worn);
                        var spare = Supply(hero, sign);
                        spare.Bonus = 3;
                        Assert.IsTrue(hero.PutInBag(bag, spare));
                    }
                    int armor = hero.ArmorClass, min = hero.DBMin, max = hero.DBMax;
                    foreach (int bonus in new[] { 1, 3 }) {
                        if (bonus == 3) {
                            bag = hero.FindItem("RedBag");
                            foreach (string sign in ContactKit) {
                                var used = hero.FindItem(sign);
                                var spare = (Item)bag.Contents.FindByCLSID(used.CLSID);
                                Assert.IsTrue(hero.TakeFromBag(bag, spare));
                                Assert.IsTrue(hero.PutInBag(bag, used));
                                hero.WearItem(spare);
                            }
                            armor += 4; // Leather armor and shield each gain two points.
                        }
                        CheckContactKit(hero, material, bonus, armor, min, max);
                        int hp = hero.HPCur, enemyHP = foe.HPCur;
                        QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
                        Assert.AreSame(foe, hero.LastAttacker);
                        Assert.Less(hero.HPCur, hp);
                        CheckContactKit(hero, material, bonus, armor, min, max);
                        Assert.IsTrue(hero.AttackTo(AttackKind.Melee, foe, null, null));
                        Assert.Less(foe.HPCur, enemyHP);
                        Console.WriteLine("Ruxicon {0} +{1} AC {2} damage {3}-{4}, net HP loss hero {5}, foe {6}",
                            material, bonus, armor, min, max, hp - hero.HPCur, enemyHP - foe.HPCur);
                        CheckContactKit(hero, material, bonus, armor, min, max);
                        game.SaveGame(Slot);
                        game.LoadGame(Slot);
                        hero = game.Player;
                        foe = (NWCreature)hero.CurrentField.FindCreature(11, 10);
                        Assert.AreEqual("Ruxicon", foe.Entry.Sign);
                        CheckContactKit(hero, material, bonus, armor, min, max);
                    }
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                } finally {
                    mace.Material = MaterialKind.mk_None;
                }
            }
        }

        private static readonly string[] ContactKit = { "LeatherArmor", "Shield_1", "Mace" };

        private static void CheckContactKit(Player hero, MaterialKind material, int bonus, int armor, int min, int max)
        {
            var bag = hero.FindItem("RedBag");
            Assert.AreSame(hero, bag.Owner);
            Assert.AreEqual(3, bag.Contents.Count);
            Assert.AreEqual(MaterialKind.mk_Steel, hero.FindItem("Shield_1").Material);
            Assert.AreEqual(MaterialKind.mk_Leather, hero.FindItem("LeatherArmor").Material);
            Assert.AreEqual(material, hero.PrimaryWeapon.Material);
            foreach (string sign in ContactKit) {
                Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, sign));
                var worn = hero.FindItem(sign);
                var spare = (Item)bag.Contents.FindByCLSID(worn.CLSID);
                Assert.AreSame(hero, worn.Owner);
                Assert.AreSame(bag, spare.Owner);
                Assert.IsTrue(worn.InUse);
                Assert.IsNotNull(hero.Body.GetOccupiedPart(worn));
                Assert.IsFalse(spare.InUse);
                Assert.AreEqual(1, spare.Count);
                Assert.AreEqual(ItemState.is_Normal, worn.State);
                Assert.AreEqual(ItemState.is_Normal, spare.State);
                Assert.AreEqual(bonus, worn.Bonus, sign);
                Assert.AreEqual(4 - bonus, spare.Bonus, sign);
            }
            Assert.AreEqual(armor, hero.ArmorClass);
            Assert.AreEqual(min, hero.DBMin);
            Assert.AreEqual(max, hero.DBMax);
        }

        private static NWCreature PlaceRuxicon(NWGameSpace game, int distance)
        {
            var hero = game.Player;
            var field = game.GetField(GlobalVars.Layer_Svartalfheim3, 1, 2);
            field.Creatures.Clear();
            field.Items.Clear();
            field.FillBackground(PlaceID.pid_Floor);
            field.FillForeground(PlaceID.pid_Undefined);
            hero.TransferTo(field.Layer.EntryID, 1, 2, 10, 10, StaticData.MapArea, true, false);
            var foe = field.AddCreature(10 + distance, 10, game.FindDataEntry("Ruxicon").GUID);
            Assert.IsTrue(foe.IsEnemy(hero));
            // Encourage a real attack instead of flight and keep both actors alive.
            foe.HPCur = foe.HPMax = 600;
            foe.ToHit = hero.ToHit = 150;
            foe.DBMin = foe.DBMax = 8;
            return foe;
        }

        [Test]
        public void Ruxicon_LongbowHitSpendsOneArrowWithoutContactOrEquipmentLoss()
        {
            using (new SeededEngine(11))
            using (var game = Start()) {
                var hero = game.Player;
                var foe = PlaceRuxicon(game, 5);
                hero.RemoveItem(hero.PrimaryWeapon);
                var bow = Supply(hero, "LongBow");
                bow.Bonus = 2;
                hero.WearItem(bow);
                var arrows = Supply(hero, "Arrow");
                arrows.Count = 3;
                hero.WearItem(arrows);
                int hp = hero.HPCur, enemyHP = foe.HPCur, armor = hero.ArmorClass;
                int min = hero.DBMin, max = hero.DBMax;
                int turn = hero.Turn;
                using (new SeededEngine(1)) {
                    game.DoPlayerAction(CreatureAction.caAttackShoot, Directions.DtEast);
                }
                // The next enemy turn clears LastAttacker. Check it at impact.
                Assert.AreSame(hero, foe.LastAttacker);
                Assert.Less(foe.HPCur, enemyHP);
                game.ProcessGameStep();
                Assert.AreEqual(turn + 1, hero.Turn);
                Assert.IsFalse(hero.IsNear(foe.Location));
                Console.WriteLine("Ruxicon from five tiles, damage {0}", enemyHP - foe.HPCur);
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                hero = game.Player;
                Assert.AreEqual(hp, hero.HPCur);
                Assert.AreEqual(armor, hero.ArmorClass);
                Assert.AreEqual(min, hero.DBMin);
                Assert.AreEqual(max, hero.DBMax);
                Assert.AreEqual("LongBow", hero.PrimaryWeapon.Entry.Sign);
                Assert.AreEqual(2, hero.PrimaryWeapon.Bonus);
                Assert.AreEqual(2, hero.FindItem("Arrow").Count);
                Assert.IsTrue(hero.FindItem("Arrow").InUse);
                Assert.IsTrue(hero.FindItem("LeatherArmor").InUse);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        // ITEM-06. Exercise actual hostile turns across a save boundary. The
        // guide's charm, theft and escape currently have no Nymph handler.
        [Test]
        public void Nymph_AdjacentAttacksLeaveArmorAndLooseWornOrPackedAshesIntact()
        {
            foreach (var sex in new[] { CreatureSex.csMale, CreatureSex.csFemale })
            foreach (var storage in new[] { "loose", "worn", "packed" }) {
                using (new SeededEngine(58))
                using (var game = Start()) {
                    var hero = game.Player;
                    var field = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
                    field.Creatures.Clear();
                    field.Items.Clear();
                    field.FillBackground(PlaceID.pid_Grass);
                    field.FillForeground(PlaceID.pid_Undefined);
                    hero.TransferTo(field.Layer.EntryID, 4, 4, 10, 10, StaticData.MapArea, true, false);
                    hero.Sex = sex;
                    // With the original mace damage this opponent flees. Lower the
                    // threat rating while keeping actual armor and equipped items.
                    hero.DBMin = hero.DBMax = 1;
                    var bag = Supply(hero, "RedBag");
                    var ring = Supply(hero, "Ring_Ashes");
                    if (storage == "worn") hero.WearItem(ring);
                    if (storage == "packed") Assert.IsTrue(hero.PutInBag(bag, ring));
                    int armor = hero.ArmorClass;
                    Assert.Greater(armor, 0);
                    var nymph = field.AddCreature(11, 10, game.FindDataEntry("Nymph").GUID);
                    Assert.IsTrue(nymph.IsEnemy(hero));
                    nymph.ToHit = 100;
                    nymph.HPCur = nymph.HPMax = 60;
                    nymph.DBMin = nymph.DBMax = 4;
                    Assert.Less(nymph.GetAttackRate(hero, 0), 0.25f);
                    int hp = hero.HPCur;
                    for (int step = 0; step < 4; step++) {
                        if (step == 2) {
                            game.SaveGame(Slot);
                            game.LoadGame(Slot);
                            hero = game.Player;
                            field = hero.CurrentField;
                            nymph = (NWCreature)field.FindCreature(11, 10);
                            Assert.IsNotNull(nymph);
                        }
                        int turn = nymph.Turn;
                        TestWorld.RunTurns(game, 1);
                        Assert.Greater(nymph.Turn, turn);
                        Assert.AreSame(nymph, field.FindCreature(11, 10));
                        Assert.AreSame(hero, field.FindCreature(10, 10));
                        Assert.AreEqual(sex, hero.Sex);
                        Assert.AreEqual(armor, hero.ArmorClass);
                        Assert.IsTrue(hero.FindItem("LeatherArmor").InUse);
                        Assert.IsTrue(hero.FindItem("Mace").InUse);
                        bag = hero.FindItem("RedBag");
                        Assert.AreSame(hero, bag.Owner);
                        Assert.AreEqual(storage == "packed" ? 1 : 0, bag.Contents.Count);
                        Assert.AreEqual(storage == "packed" ? 0 : 1, QuestAcquisitionTests.CountItems(hero, "Ring_Ashes"));
                        ring = storage == "packed" ? (Item)bag.Contents[0] : hero.FindItem("Ring_Ashes");
                        Assert.AreEqual("Ring_Ashes", ring.Entry.Sign);
                        Assert.AreSame(storage == "packed" ? (object)bag : hero, ring.Owner);
                        Assert.AreEqual(storage == "worn", ring.InUse);
                        Assert.AreEqual(storage == "worn" ? 1 : 0, hero.GetAbility(AbilityID.Resist_Heat));
                        Assert.AreEqual(0, nymph.Items.Count);
                        Assert.AreEqual(0, field.Items.Count);
                    }
                    Console.WriteLine("Nymph {0} {1}: HP {2} to {3}, armor {4}", sex, storage, hp, hero.HPCur, armor);
                    Assert.Less(hero.HPCur, hp);
                    Assert.AreSame(nymph, hero.LastAttacker);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        [Test]
        public void GuardDeath_DroppedRingStaysUnequippedAfterPickupAndReload()
        {
            foreach (var state in new[] { ItemState.is_Normal, ItemState.is_Cursed }) {
                using (new SeededEngine(58)) {
                    using (var game = Start()) {
                        var hero = game.Player;
                        var guard = hero.CurrentField.AddCreature(hero.PosX - 1, hero.PosY, GlobalVars.cid_Guardsman);
                        var ring = Item.CreateItem(guard, game.FindDataEntry("Ring_Ashes").GUID, true);
                        ring.State = state;
                        guard.WearItem(ring);
                        Assert.IsNotNull(guard.Body.GetOccupiedPart(ring));
                        Assert.AreEqual(1, guard.GetAbility(AbilityID.Resist_Heat));

                        guard.Death("Staged guard death", null);
                        Assert.AreEqual(CreatureState.Dead, guard.State);
                        Assert.AreSame(hero.CurrentField, ring.Owner);
                        Assert.AreEqual(guard.Location, ring.Location);
                        Assert.IsFalse(ring.InUse, state + " ring on the ground");
                        Assert.IsNull(guard.Body.GetOccupiedPart(ring));
                        Assert.AreEqual(0, guard.GetAbility(AbilityID.Resist_Heat));

                        game.DoPlayerAction(CreatureAction.caMove, Directions.DtWest);
                        game.ProcessGameStep();
                        Assert.AreEqual(ring.Location, hero.Location);
                        game.DoPlayerAction(CreatureAction.caItemPickup, ring.UID);
                        game.ProcessGameStep();
                        Assert.AreSame(ring, hero.FindItem("Ring_Ashes"));
                        CheckUnwornRing(hero, state);
                        game.SaveGame(Slot);
                        LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                    }
                    using (var game = TravelTests.Load()) {
                        CheckUnwornRing(game.Player, state);
                        LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                    }
                }
            }
        }

        private static void CheckUnwornRing(Player hero, ItemState state)
        {
            var ring = hero.FindItem("Ring_Ashes");
            Assert.IsNotNull(ring);
            Assert.AreSame(hero, ring.Owner);
            Assert.AreEqual(state, ring.State);
            Assert.IsFalse(ring.InUse);
            Assert.IsNull(hero.Body.GetOccupiedPart(ring));
            Assert.AreEqual(0, hero.GetAbility(AbilityID.Resist_Heat));
        }

        [Test]
        public void SwitchBody_OldGearDoesNotReduceNewBodyStats()
        {
            using (new SeededEngine(58))
            using (var game = Start()) {
                var hero = game.Player;
                var target = hero.CurrentField.AddCreature(hero.PosX - 1, hero.PosY, game.FindDataEntry("Rat").GUID);
                var mace = hero.PrimaryWeapon;
                Assert.AreEqual("Mace", mace.Entry.Sign);
                Assert.IsTrue(mace.InUse);
                Assert.Greater(hero.ArmorClass, 0);

                hero.SwitchBody(target);
                Assert.AreEqual(target.ArmorClass, hero.ArmorClass);
                Assert.AreEqual(target.DBMin, hero.DBMin);
                Assert.AreEqual(target.DBMax, hero.DBMax);
                Assert.AreSame(hero.CurrentField, mace.Owner);
                Assert.IsFalse(mace.InUse);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        // Guide pp. 40, 54 and 56. Compare the same hero with the matching
        // resistance ring on and off, isolating the climate from enemy turns.
        private static void CheckClimate(string sign, bool bridge, int message)
        {
            var game = Start();
            var player = game.Player;
            Item ring = Supply(player, sign);
            player.WearItem(ring);
            Assert.IsTrue(ring.InUse);
            if (bridge) {
                player.TransferTo(GlobalVars.Layer_Midgard, 1, 6, 46, 1, StaticData.MapArea, true, false);
                Assert.AreEqual(GlobalVars.Land_Bifrost, player.CurrentField.LandID);
            } else {
                // Exclude incidental hazards from a random landing in Niflheim.
                var field = game.GetField(GlobalVars.Layer_Niflheim, 0, 0);
                Assert.IsNull(field.FindCreature(40, 8));
                var tile = field.GetTile(40, 8);
                tile.Background = PlaceID.pid_Floor;
                tile.Foreground = PlaceID.pid_Undefined;
                player.TransferTo(GlobalVars.Layer_Niflheim, 0, 0, 40, 8, StaticData.MapArea, true, false);
                Assert.AreEqual(GlobalVars.Layer_Niflheim, player.LayerID);
            }
            player.DoTurn();
            Assert.AreEqual(CreatureState.Alive, player.State, "protected before reload");
            player = Reload(game).Player;
            player.DoTurn();
            Assert.AreEqual(CreatureState.Alive, player.State, "protected after reload");
            player.RemoveItem(player.FindItem(sign));
            var messages = ((TestHost)GlobalVars.nwrHost).Messages;
            messages.Clear();
            using (new SeededEngine(1)) {
                player.DoTurn();
            }
            Assert.AreEqual(CreatureState.Dead, player.State);
            CollectionAssert.Contains(messages, BaseLocale.Format(message, new object[] { player.Name }));
        }

        [Test]
        public void AshesProtectsOnBifrost_UntilRemoved()
        {
            CheckClimate("Ring_Ashes", true, RS.rs_BifrostFlameDeath);
        }

        // LOST-05 supplies both items. This records the remake's current
        // behavior against Bifrost, a Flame scroll and a physical hit.
        [Test]
        public void BlazingCapeAndAshes_BifrostBeforeAndAfterReload()
        {
            CheckCapeOnBifrost(false, false);
            CheckCapeOnBifrost(true, false);
            CheckCapeOnBifrost(false, true);
            CheckCapeOnBifrost(true, true);
        }

        private static void CheckCapeOnBifrost(bool wearCape, bool wearAshes)
        {
            using (new SeededEngine(69)) {
                using (var game = Start()) {
                    var player = game.Player;
                    Item helmet = player.GetItemByEquipmentKind(BodypartType.bp_Head);
                    if (helmet != null) player.RemoveItem(helmet);
                    Item cape = Supply(player, "BlazingCape");
                    Item ashes = Supply(player, "Ring_Ashes");
                    if (wearCape) player.WearItem(cape);
                    if (wearAshes) player.WearItem(ashes);
                    player.TransferTo(GlobalVars.Layer_Midgard, 1, 6, 46, 1, StaticData.MapArea, true, false);
                    game.SaveGame(Slot);
                    CheckCapeClimateTurn(player, wearCape, wearAshes);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
                using (var loaded = HarnessBootstrap.Init(Root)) {
                    loaded.LoadGame(Slot);
                    CheckCapeClimateTurn(loaded.Player, wearCape, wearAshes);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                }
            }
        }

        private static void CheckCapeClimateTurn(Player player, bool wearCape, bool wearAshes)
        {
            Assert.AreEqual(GlobalVars.Land_Bifrost, player.CurrentField.LandID);
            CheckCapeEquipment(player, wearCape, wearAshes);

            var messages = ((TestHost)GlobalVars.nwrHost).Messages;
            messages.Clear();
            int turn = player.Turn;
            using (new SeededEngine(1)) {
                player.DoTurn();
            }
            if (wearAshes) Assert.AreEqual(turn + 1, player.Turn);

            string death = BaseLocale.Format(RS.rs_BifrostFlameDeath, new object[] { player.Name });
            Assert.AreEqual(wearAshes ? CreatureState.Alive : CreatureState.Dead, player.State);
            Assert.AreEqual(!wearAshes, messages.Contains(death));
            Console.WriteLine("Bifrost with cape={0}, Ashes={1}: {2}", wearCape, wearAshes, player.State);
        }

        [Test]
        public void BlazingCapeAndAshes_FlameAndMeleeAfterBothRemovalOrders()
        {
            CheckCapeRemovalOrder(true);
            CheckCapeRemovalOrder(false);
        }

        private static void CheckCapeRemovalOrder(bool removeCapeFirst)
        {
            using (new SeededEngine(69)) {
                var game = Start();
                try {
                    var player = game.Player;
                    Item helmet = player.GetItemByEquipmentKind(BodypartType.bp_Head);
                    if (helmet != null) player.RemoveItem(helmet);
                    Item armor = player.GetItemByEquipmentKind(BodypartType.bp_Torso);
                    if (armor != null) player.RemoveItem(armor);
                    int baselineArmor = player.ArmorClass;
                    Item cape = Supply(player, "BlazingCape");
                    Item ashes = Supply(player, "Ring_Ashes");
                    CheckCapeLoadout(game, false, false, baselineArmor);

                    player.WearItem(cape);
                    player.WearItem(ashes);
                    player.DoTurn();
                    CheckCapeLoadout(game, true, true, baselineArmor);
                    game = Reload(game);
                    player = game.Player;
                    CheckCapeLoadout(game, true, true, baselineArmor);

                    string first = removeCapeFirst ? "BlazingCape" : "Ring_Ashes";
                    string second = removeCapeFirst ? "Ring_Ashes" : "BlazingCape";
                    Console.WriteLine("Removing {0}, then {1}", first, second);
                    player.RemoveItem(player.FindItem(first));
                    player.DoTurn();
                    CheckCapeLoadout(game, !removeCapeFirst, removeCapeFirst, baselineArmor);
                    game = Reload(game);
                    player = game.Player;
                    CheckCapeLoadout(game, !removeCapeFirst, removeCapeFirst, baselineArmor);

                    player.RemoveItem(player.FindItem(second));
                    player.DoTurn();
                    CheckCapeLoadout(game, false, false, baselineArmor);
                    game = Reload(game);
                    CheckCapeLoadout(game, false, false, baselineArmor);
                    LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                } finally {
                    game.Dispose();
                }
            }
        }

        private static void CheckCapeEquipment(Player player, bool wearCape, bool wearAshes)
        {
            Item cape = player.FindItem("BlazingCape");
            Item ashes = player.FindItem("Ring_Ashes");
            Assert.IsNotNull(cape);
            Assert.IsNotNull(ashes);
            Assert.AreEqual(wearCape, cape.InUse);
            Assert.AreEqual(wearAshes, ashes.InUse);
            Assert.AreEqual(wearCape, player.Body.GetOccupiedPart(cape) != null);
            Assert.AreEqual(wearAshes, player.Body.GetOccupiedPart(ashes) != null);
            Assert.AreEqual(wearAshes ? 1 : 0, player.GetAbility(AbilityID.Resist_Heat));
            if (wearCape) Assert.AreSame(cape, player.GetItemByEquipmentKind(BodypartType.bp_Head));
        }

        private static void CheckCapeLoadout(NWGameSpace game, bool wearCape, bool wearAshes, int baselineArmor)
        {
            var player = game.Player;
            CheckCapeEquipment(player, wearCape, wearAshes);
            // The generic equipment calculation adds one to each item's
            // listed defense. Both supplied pieces have zero listed defense.
            int armorBonus = (wearCape ? 1 : 0) + (wearAshes ? 1 : 0);
            Assert.AreEqual(baselineArmor + armorBonus, player.ArmorClass);

            player.HPMax = player.HPCur = 100;
            Item flame = Supply(player, "Scroll_Flame");
            using (new SeededEngine(1)) {
                player.UseItem(flame, null);
            }
            Assert.AreEqual(-1, player.Items.IndexOf(flame), "flame scroll was read");
            int flameDamage = 100 - player.HPCur;
            Assert.AreEqual(wearAshes ? 0 : 5, flameDamage);

            var rat = TestWorld.PlaceCreatureNearPlayer(game, game.FindDataEntry("Rat").GUID);
            Assert.IsTrue(player.IsNear(rat.Location));
            rat.DBMin = rat.DBMax = 8;
            player.HPMax = player.HPCur = 100;
            int attackerHP = rat.HPCur;
            Assert.Greater(attackerHP, 0);
            using (new SeededEngine(1)) {
                Assert.IsTrue(rat.AttackTo(AttackKind.Melee, player, null, null), "rat must land the hit");
            }
            Assert.AreSame(rat, player.LastAttacker);
            Assert.AreEqual(92, player.HPCur);
            Assert.AreEqual(attackerHP, rat.HPCur);
            Assert.IsNull(rat.Effects.FindEffectByID(EffectID.eid_Burns));
            Console.WriteLine("Cape={0}, Ashes={1}, armor +{2}: flame {3} HP, melee {4} HP, attacker {5} HP lost",
                wearCape, wearAshes, armorBonus, flameDamage, 100 - player.HPCur, attackerHP - rat.HPCur);
        }

        [Test]
        public void InsulationProtectsInNiflheim_UntilRemoved()
        {
            CheckClimate("Ring_Insulation", false, RS.rs_NiflheimFrostDeath);
        }

        [Test]
        public void EquippedMaceAndTwoHandedBow_ReserveTheCorrectHandsAfterReload()
        {
            NWGameSpace game = Start();
            Player player = game.Player;
            Item mace = player.PrimaryWeapon;
            Assert.IsNotNull(mace);
            Item bow = Supply(player, "LongBow");
            Item shield = Supply(player, "Shield_3");
            Assert.IsFalse(player.CanBeUsed(bow), "mace occupies right hand");
            player.RemoveItem(mace);
            player.WearItem(shield);
            Assert.IsFalse(player.CanBeUsed(bow), "shield occupies left hand");
            player.RemoveItem(shield);
            Assert.IsTrue(player.CanBeUsed(bow));
            player.WearItem(bow);
            Assert.IsFalse(player.CanBeUsed(shield));

            player = Reload(game).Player;
            bow = player.PrimaryWeapon;
            Assert.AreEqual("LongBow", bow.Entry.Sign);
            shield = player.FindItem("Shield_3");
            Assert.IsNotNull(shield);
            Assert.IsFalse(player.CanBeUsed(shield), "loaded bow needs both hands");
            player.RemoveItem(bow);
            Assert.IsTrue(player.CanBeUsed(shield));
            Assert.IsTrue(player.CanBeUsed(player.FindItem("Mace")));
        }

        private static void Enchant(Player player, Item target)
        {
            var scroll = Supply(player, "Scroll_Enchantment");
            var ext = new EffectExt();
            ext.SetParam(EffectParams.ep_Item, target);
            int bonus = target.Bonus;
            player.UseItem(scroll, ext);
            Assert.AreEqual(-1, player.Items.IndexOf(scroll));
            Assert.Greater(target.Bonus, bonus);
        }

        [Test]
        public void ShootingFromEnchantedStack_PreservesArrowBonusAndBlessing()
        {
            using (new SeededEngine(69))
            using (var game = Start()) {
                var player = game.Player;
                player.RemoveItem(player.PrimaryWeapon);
                player.WearItem(Supply(player, "LongBow"));
                var arrows = Supply(player, "Arrow");
                arrows.Count = 2;
                arrows.State = ItemState.is_Blessed;
                player.WearItem(arrows);
                Enchant(player, arrows);
                int bonus = arrows.Bonus;

                // Give the rat enough HP to measure the hit without killing it.
                var rat = TestWorld.PlaceCreatureNearPlayer(game, game.FindDataEntry("Rat").GUID);
                Assert.IsTrue(player.IsNear(rat.Location));
                rat.HPMax = rat.HPCur = 100;
                var field = player.CurrentField;
                Assert.IsNull(field.FindItem(rat.PosX, rat.PosY));
                int dir = Directions.GetDirByCoords(player.PosX, player.PosY, rat.PosX, rat.PosY);
                // Fix the hit and breakage rolls. Inspect the impact before the world advances.
                using (new SeededEngine(1)) {
                    game.DoPlayerAction(CreatureAction.caAttackShoot, dir);
                }
                Assert.AreSame(player, rat.LastAttacker);
                Assert.AreEqual(1, arrows.Count);
                Assert.IsTrue(arrows.InUse);
                Assert.AreEqual(bonus, arrows.Bonus);
                Assert.AreEqual(ItemState.is_Blessed, arrows.State);
                var fired = (Item)field.FindItem(rat.PosX, rat.PosY);
                Assert.IsNotNull(fired);
                Assert.AreEqual("Arrow", fired.Entry.Sign);
                Assert.AreEqual(1, fired.Count);
                Assert.IsFalse(fired.InUse);
                Console.WriteLine("Shot from +{0} blessed stack landed +{1} {2}, damage {3}",
                    bonus, fired.Bonus, fired.State, 100 - rat.HPCur);
                Assert.AreEqual(bonus, fired.Bonus);
                Assert.AreEqual(ItemState.is_Blessed, fired.State);
                Assert.Greater(100 - rat.HPCur, bonus);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        // ITEM-11. Keep pre-#124 saves compatible when worn armor gains defense.
        // A stored bonus and an applied defense bonus are separate observations.
        [Test]
        public void LegacyWornLeather_StoresBonusOnlyOnItemAndRebuildsArmorOnLoad()
        {
            using var game = Start();
            var hero = game.Player;
            var leather = hero.FindItem("LeatherArmor");
            Assert.IsTrue(leather.InUse);
            Assert.AreEqual(0, leather.Bonus);
            int before = hero.ArmorClass;

            // Build the old save by changing only the item record, leaving
            // the original AC intact. Locate it without assuming byte offsets.
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            hero.SaveToStream(writer, NWGameSpace.RGF_Version);
            byte[] legacy = stream.ToArray();
            stream.SetLength(0);
            leather.SaveToStream(writer, NWGameSpace.RGF_Version);
            int offset = legacy.AsSpan().IndexOf(stream.ToArray());
            Assert.GreaterOrEqual(offset, 0);
            hero.RemoveItem(leather);
            leather.Bonus = 7;
            hero.WearItem(leather);
            stream.SetLength(0);
            leather.SaveToStream(writer, NWGameSpace.RGF_Version);
            stream.ToArray().CopyTo(legacy, offset);

            stream.SetLength(0);
            hero.SaveToStream(writer, NWGameSpace.RGF_Version);
            CollectionAssert.AreEqual(legacy, stream.ToArray());
            using var reader = new BinaryReader(new MemoryStream(legacy));
            hero.LoadFromStream(reader, NWGameSpace.RGF_Version);
            Assert.AreEqual(before + 7, hero.ArmorClass);
            hero.RemoveItem(hero.FindItem("LeatherArmor"));
            Assert.AreEqual(2, hero.ArmorClass);
        }

        [Test]
        public void Enchantment_WornArmorAndBracersGainDefenseExactlyOnce()
        {
            foreach (string sign in new[] { "LeatherArmor", "ChainMail", "PlateMail", "Bracers" })
            using (new SeededEngine(23))
            using (var game = Start()) {
                var hero = game.Player;
                var leather = hero.FindItem("LeatherArmor");
                hero.RemoveItem(leather);
                int baseline = hero.ArmorClass;
                var armor = sign == "LeatherArmor" ? leather : Supply(hero, sign);
                armor.Bonus = 0;
                hero.WearItem(armor);
                Assert.IsTrue(armor.InUse, sign);
                int before = hero.ArmorClass;
                Assert.Greater(before, baseline);
                armor.Identified = false;
                FieldPlay.UseScrollOn(game, Supply(hero, "Scroll_Enchantment"), EffectID.eid_Enchantment, armor);
                int bonus = armor.Bonus;
                Assert.Greater(bonus, 0);
                Assert.IsTrue(armor.Identified);
                Console.WriteLine("{0} +{1}, AC {2} to {3}", sign, bonus, before, hero.ArmorClass);
                int expected = before + bonus;
                Assert.AreEqual(expected, hero.ArmorClass, sign);
                game.SaveGame(Slot);
                game.LoadGame(Slot);
                hero = game.Player;
                armor = hero.FindItem(sign);
                Assert.IsTrue(armor.InUse);
                Assert.AreEqual(bonus, armor.Bonus);
                Assert.AreEqual(expected, hero.ArmorClass);
                // A second scroll on reloaded armor must add only its increment.
                FieldPlay.UseScrollOn(game, Supply(hero, "Scroll_Enchantment"), EffectID.eid_Enchantment, armor);
                Assert.Greater(armor.Bonus, bonus);
                expected = before + armor.Bonus;
                Assert.AreEqual(expected, hero.ArmorClass);
                hero.RemoveItem(armor);
                Assert.AreEqual(baseline, hero.ArmorClass);
                hero.WearItem(armor);
                Assert.AreEqual(expected, hero.ArmorClass);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void EnchantEquippedShield_ReloadAndRemoveRestoresOriginalArmor()
        {
            using (new SeededEngine(69)) {
                var game = Start();
                var player = game.Player;
                int baseline = player.ArmorClass;
                var shield = Supply(player, "Shield_3");
                Enchant(player, shield);
                Assert.AreEqual(baseline, player.ArmorClass, "shield in pack");
                player.WearItem(shield);
                Assert.IsTrue(shield.InUse);
                Assert.AreEqual(baseline + shield.GetAttribute(ItemAttribute.ia_Defense), player.ArmorClass);

                int before = player.ArmorClass;
                Enchant(player, shield);
                int expected = baseline + shield.GetAttribute(ItemAttribute.ia_Defense);
                Assert.Greater(expected, before);
                int enchanted = player.ArmorClass;
                using (var loaded = Reload(game)) {
                    player = loaded.Player;
                    shield = player.FindItem("Shield_3");
                    Assert.IsTrue(shield.InUse);
                    Assert.IsNotNull(player.Body.GetOccupiedPart(shield));
                    Assert.AreEqual(enchanted, player.ArmorClass);
                    player.RemoveItem(shield);
                    Console.WriteLine("Armor before {0}, enchanted {1} (expected {2}), after removal {3}",
                        baseline, enchanted, expected, player.ArmorClass);
                    Assert.AreEqual(baseline, player.ArmorClass, "removed after reload");
                    Assert.AreEqual(expected, enchanted);
                    player.WearItem(shield);
                    Assert.AreEqual(expected, player.ArmorClass, "worn again");
                }
            }
        }

        // Strategy Guide pp. 3, 40, 46 and 48. The fixture has ten fingers.
        [Test]
        public void FullHands_RejectEleventhRingBeforeAndAfterReload()
        {
            NWGameSpace game = Start();
            Player player = game.Player;
            Item startingRing = player.FindItem("Ring_SoulTrapping");
            Assert.IsTrue(startingRing.InUse);
            player.RemoveItem(startingRing);
            for (int i = 0; i < 10; i++) {
                Item ring = Supply(player, "Ring_Ashes");
                Assert.IsTrue(player.CanBeUsed(ring));
                player.WearItem(ring);
            }
            Item extra = Supply(player, "Ring_Insulation");
            Assert.IsFalse(player.CanBeUsed(extra));
            player.WearItem(extra);
            Assert.IsFalse(extra.InUse, "no free finger");
            Assert.IsTrue(player.HasAffect(EffectID.eid_Ice));

            player = Reload(game).Player;
            extra = player.FindItem("Ring_Insulation");
            Assert.IsNotNull(extra);
            Assert.IsFalse(player.CanBeUsed(extra));
            Item ashes = player.FindItem("Ring_Ashes");
            player.RemoveItem(ashes);
            Assert.IsTrue(player.CanBeUsed(extra));
            player.WearItem(extra);
            Assert.IsFalse(player.HasAffect(EffectID.eid_Ice));
            Assert.IsFalse(player.HasAffect(EffectID.eid_Fire));
        }

        [Test]
        public void TwoAshesRings_ReloadAndRemovePreservesUnderlyingHeatResistance()
        {
            foreach (int initial in new[] { 0, 1 }) {
                var game = Start();
                var player = game.Player;
                player.SetAbility(AbilityID.Resist_Heat, initial);
                player.WearItem(Supply(player, "Ring_Ashes"));
                Assert.AreEqual(initial + 1, player.GetAbility(AbilityID.Resist_Heat));
                player.WearItem(Supply(player, "Ring_Ashes"));
                Assert.AreEqual(initial + 2, player.GetAbility(AbilityID.Resist_Heat));

                using (var loaded = Reload(game)) {
                    player = loaded.Player;
                    Assert.AreEqual(initial + 2, player.GetAbility(AbilityID.Resist_Heat));
                    int remaining = 2;
                    for (int i = 0; i < player.Items.Count; i++) {
                        var ring = player.Items[i];
                        if (ring.Entry.Sign != "Ring_Ashes") continue;
                        Assert.IsTrue(ring.InUse);
                        Assert.IsNotNull(player.Body.GetOccupiedPart(ring));
                        player.RemoveItem(ring);
                        Assert.IsFalse(ring.InUse);
                        Assert.IsNull(player.Body.GetOccupiedPart(ring));
                        remaining--;
                        int heat = initial + remaining;
                        Assert.AreEqual(heat, player.GetAbility(AbilityID.Resist_Heat));
                        Assert.AreEqual(heat == 0, player.HasAffect(EffectID.eid_Fire));
                        Assert.AreEqual(heat == 0, player.HasAffect(EffectID.eid_FireTrap));
                        Assert.IsTrue(player.HasAffect(EffectID.eid_Ice));
                    }
                    Assert.AreEqual(0, remaining);
                }
            }
        }

        [Test]
        public void CursedRing_RemovalRefusedWithoutReleasingFinger()
        {
            Player player = Start().Player;
            Item ring = Supply(player, "Ring_Immunity");
            Assert.IsTrue(player.HasAffect(EffectID.eid_Poisoned));
            ring.State = ItemState.is_Cursed;
            player.WearItem(ring);
            Assert.IsFalse(player.HasAffect(EffectID.eid_Poisoned));
            var finger = player.Body.GetOccupiedPart(ring);
            Assert.IsNotNull(finger);
            player.RemoveItem(ring);
            Assert.IsTrue(ring.InUse);
            Assert.AreSame(ring, finger.Item);
            Assert.IsFalse(player.HasAffect(EffectID.eid_Poisoned));
            ring.State = ItemState.is_Normal;
            player.RemoveItem(ring);
            Assert.IsNull(finger.Item);
            Assert.IsTrue(player.HasAffect(EffectID.eid_Poisoned));
        }
    }
}
