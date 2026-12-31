using System;
using BSLib;
using NUnit.Framework;
using NWR.Creatures;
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
    public class RangedPursuitTests
    {
        [Test]
        public void WoodsmanRetreatAfterHit_ArcherRecoversArrowOrReturnsFirePastBolt()
        {
            foreach (string sign in new[] { "Arrow", "Bolt" })
            using (new SeededEngine(59))
            using (var game = HarnessBootstrap.Init(AppDomain.CurrentDomain.BaseDirectory)) {
                game.InitBegin();
                game.SelectHero("Woodsman", "Pursuit");
                game.InitEnd();
                var hero = game.Player;
                var field = game.GetField(GlobalVars.Layer_Midgard, 4, 4);
                TestWorld.ClearCreatures(field);
                for (int x = 8; x <= 15; x++)
                    Assert.IsNull(field.FindCreature(x, 10), "Occupied firing lane at " + x);
                field.Items.Clear();
                field.Features.Clear(); // Generated gates can still transport a retreating hero.
                field.FillBackground(PlaceID.pid_Floor);
                field.FillForeground(PlaceID.pid_Undefined);
                hero.TransferTo(GlobalVars.Layer_Midgard, 4, 4, 10, 10, StaticData.MapArea, true, false);
                NWCreature foe;
                using (new SeededEngine(1))
                    foe = game.AddCreatureEx(hero.LayerID, 4, 4, 15, 10, game.FindDataEntry("Archer").GUID);
                // Retain the starter kit in the pack for the staged crossbow swap.
                if (sign == "Bolt") {
                    hero.FindItem("Arrow").Count = 10;
                    hero.RemoveItem(hero.FindItem("Arrow"));
                    hero.RemoveItem(hero.PrimaryWeapon);
                    hero.WearItem(TestWorld.SpawnItem(hero, "CrossBow", 1, true));
                    hero.WearItem(TestWorld.SpawnItem(hero, sign, 10, true));
                }
                var ammo = hero.FindItem(sign);
                ammo.State = hero.PrimaryWeapon.State = ItemState.is_Normal;
                ammo.Bonus = hero.PrimaryWeapon.Bonus = 0;
                ammo.Count = 10;
                Assert.AreEqual(sign == "Bolt" ? "CrossBow" : "LongBow", hero.PrimaryWeapon.Entry.Sign);
                Assert.AreSame(ammo, hero.GetWeaponAmmo(hero.PrimaryWeapon));
                Assert.AreEqual("LongBow", foe.PrimaryWeapon.Entry.Sign);
                int quiver = foe.FindItem("Arrow").Count;
                int turn = hero.Turn, hp = hero.HPCur, enemyHP = foe.HPCur;
                float weight = hero.TotalWeight;

                // Check the impact before the sentient opponent gets a chance to
                // retrieve a projectile or regenerate. Never drive its brain directly.
                using (new SeededEngine(1)) {
                    game.DoPlayerAction(CreatureAction.caAttackShoot, Directions.DtEast);
                    Assert.AreSame(hero, foe.LastAttacker);
                    Assert.Less(foe.HPCur, enemyHP);
                    Assert.Greater(foe.HPCur, 0);
                    Assert.AreEqual(9, ammo.Count);
                    Assert.AreEqual(weight - (sign == "Bolt" ? 2 : 1), hero.TotalWeight);
                    Assert.AreEqual(1, field.Items.Count);
                    var spent = field.Items[0];
                    Assert.AreEqual(sign, spent.Entry.Sign);
                    Assert.AreEqual(1, spent.Count);
                    Assert.AreEqual(foe.Location, spent.Location);
                    Console.WriteLine("{0} hit for {1} at five tiles", sign, enemyHP - foe.HPCur);
                    game.ProcessGameStep();
                    Assert.AreEqual(turn + 1, hero.Turn);
                    Assert.IsTrue(foe.IsEnemy(hero));
                    for (int step = 0; step < 2; step++)
                        QuestAcquisitionTests.Act(game, CreatureAction.caMove, Directions.DtWest);
                    Assert.AreEqual(new ExtPoint(8, 10), hero.Location);
                    Assert.AreEqual(9, hero.GetAmmoCount(hero.PrimaryWeapon));

                    // These are two seeded outcomes, not general AI preferences.
                    if (sign == "Arrow") {
                        Assert.AreEqual(quiver + 1, foe.FindItem("Arrow").Count);
                        Assert.AreEqual(0, field.Items.Count);
                        Assert.AreEqual(hp, hero.HPCur);
                    } else {
                        Assert.AreEqual(quiver - 1, foe.FindItem("Arrow").Count);
                        Assert.Less(hero.HPCur, hp);
                        Assert.AreEqual(new ExtPoint(15, 10), spent.Location);
                        Assert.GreaterOrEqual(field.Items.IndexOf(spent), 0);
                        Assert.AreEqual(2, field.Items.Count);
                        int arrows = QuestAcquisitionTests.CountItems(hero, "Arrow");
                        var incoming = field.Items[field.Items[0] == spent ? 1 : 0];
                        Assert.AreEqual("Arrow", incoming.Entry.Sign);
                        Assert.AreEqual(hero.Location, incoming.Location);
                        QuestAcquisitionTests.Act(game, CreatureAction.caItemPickup, incoming.UID);
                        Assert.AreEqual(turn + 4, hero.Turn);
                        Assert.AreEqual(arrows + 1, QuestAcquisitionTests.CountItems(hero, "Arrow"));
                        Assert.AreEqual(9, hero.GetAmmoCount(hero.PrimaryWeapon));
                    }
                }
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
