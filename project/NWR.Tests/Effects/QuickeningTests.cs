using System;
using System.IO;
using NUnit.Framework;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Integration;
using NWR.Tests.Integration.Scenarios;
using NWR.Tests.Quests;

namespace NWR.Tests.Effects
{
    [TestFixture]
    public class QuickeningTests
    {
        private const string Amulet = "Amulet_Quickening", Eye = "Amulet_SertrudEye";
        private const int Slot = SaveLoadScenarios.TestSlot;

        private static NWGameSpace Start()
        {
            SaveLoadScenarios.CopyFixtureToSlot(AppDomain.CurrentDomain.BaseDirectory, "slot8", Slot);
            return TravelTests.Load();
        }

        private static void Reload(NWGameSpace game)
        {
            game.SaveGame(Slot);
            game.LoadGame(Slot);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
        }

        private static void Messages(int fades, int hints, int eyes)
        {
            var messages = ((TestHost)GlobalVars.nwrHost).Messages;
            Assert.AreEqual(fades, messages.FindAll(m => m == "The glow of your amulet begins to fade.").Count, "225");
            Assert.AreEqual(hints, messages.FindAll(m => m == "A faint, watchful eye appears within your amulet.").Count, "285");
            Assert.AreEqual(eyes, messages.FindAll(m => m == "The light fades from your amulet, revealing an Eye of Sertrud.").Count, "300");
        }

        private static void Wait(NWGameSpace game, int turns)
        {
            for (int i = 0; i < turns; i++) QuestAcquisitionTests.Act(game, CreatureAction.caWait, 0);
        }

        private static Item Neck(Player hero, string sign, int speed)
        {
            var item = hero.GetItemByEquipmentKind(BodypartType.bp_Neck);
            Assert.IsNotNull(item);
            Assert.AreEqual(sign, item.Entry.Sign);
            Assert.AreEqual(1, item.Count);
            Assert.AreSame(hero, item.Owner);
            Assert.AreEqual(ItemState.is_Normal, item.State);
            Assert.AreEqual(sign == Eye ? "amulet of Sertrud Eye" : "amulet of quickening", item.Name);
            Assert.AreEqual(speed, hero.Speed);
            var effect = hero.Effects.FindEffectByID(EffectID.eid_Speedup);
            if (sign == Eye) Assert.IsNull(effect);
            else Assert.AreSame(item, effect.Source);
            return item;
        }

        [Test]
        public void WornTurns_KeepFullSpeedUntilEyeAndSpendItInGrynr()
        {
            using (new SeededEngine(94))
            using (var game = Start()) {
                var hero = game.Player;
                int initial = hero.Speed;
                var worn = TestWorld.SpawnItem(hero, Amulet, 1, true);
                var spare = TestWorld.SpawnItem(hero, Amulet, 1, true);
                worn.State = spare.State = ItemState.is_Normal;
                QuestAcquisitionTests.Act(game, CreatureAction.caItemWear, worn.UID);
                int speed = hero.Speed;
                Assert.Greater(speed, initial);
                Assert.AreSame(worn, Neck(hero, Amulet, speed));
                Wait(game, 223);
                game.ProcessGameStep();
                worn.InUse = true;
                Assert.AreEqual(224, hero.Turn);
                Messages(0, 0, 0);
                Reload(game);
                Neck(hero, Amulet, speed);
                Wait(game, 1);
                Messages(1, 0, 0);
                Reload(game);
                Wait(game, 59);
                Messages(1, 0, 0);
                Neck(hero, Amulet, speed);
                Wait(game, 1);
                Messages(1, 1, 0);
                Reload(game);
                Wait(game, 14);
                Assert.AreEqual(299, hero.Turn);
                Messages(1, 1, 0);
                Reload(game);
                worn = Neck(hero, Amulet, speed);
                Wait(game, 1);
                Assert.AreSame(worn, Neck(hero, Eye, initial));
                Messages(1, 1, 1);
                Reload(game);
                Wait(game, 1);
                Assert.AreEqual(301, hero.Turn);
                Messages(1, 1, 1);
                var eye = Neck(hero, Eye, initial);
                Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, Eye));
                Assert.AreEqual(1, QuestAcquisitionTests.CountItems(hero, Amulet));
                spare = hero.FindItem(Amulet);
                Assert.IsFalse(spare.InUse);
                Assert.IsFalse(hero.CanBeUsed(spare));
                QuestAcquisitionTests.Act(game, CreatureAction.caItemRemove, eye.UID);
                Assert.IsFalse(eye.InUse);
                Assert.AreEqual(initial, hero.Speed);
                Assert.IsTrue(hero.CanBeUsed(spare));

                // Stage travel. Drop the control first into the very same pit.
                hero.TransferTo(GlobalVars.Layer_GrynrHalls, 0, 0, 26, 7, StaticData.MapArea, true, false);
                var field = hero.CurrentField;
                var tile = field.GetTile(hero.PosX, hero.PosY);
                Assert.AreEqual(PlaceID.pid_SmallPit, tile.ForeBase);
                QuestAcquisitionTests.Act(game, CreatureAction.caItemDrop, spare.UID);
                Assert.AreEqual(PlaceID.pid_SmallPit, tile.ForeBase);
                QuestAcquisitionTests.Act(game, CreatureAction.caItemDrop, eye.UID);
                Assert.AreNotEqual(PlaceID.pid_SmallPit, tile.ForeBase);
                Assert.AreSame(spare, field.Items.FindByCLSID(spare.CLSID));
                Assert.IsNull(field.Items.FindByCLSID(GlobalVars.iid_Amulet_SertrudEye));
                Assert.IsNull(hero.FindItem(Eye));
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void TwoAmulets_PauseInBagAndOnFloorResumeIndependently()
        {
            using (new SeededEngine(94))
            using (var game = Start()) {
                var hero = game.Player;
                int initial = hero.Speed;
                var bag = TestWorld.SpawnItem(hero, "RedBag", 1, true);
                var first = TestWorld.SpawnItem(hero, Amulet, 1, true);
                first.State = ItemState.is_Normal;
                hero.WearItem(first);
                for (int i = 0; i < 225; i++) hero.DoTurn();
                Assert.IsTrue(hero.PutInBag(bag, first));
                Assert.AreEqual(initial, hero.Speed);
                var second = TestWorld.SpawnItem(hero, Amulet, 1, true);
                second.State = ItemState.is_Normal;
                hero.WearItem(second);
                for (int i = 0; i < 224; i++) hero.DoTurn();
                Messages(1, 0, 0);
                hero.RemoveItem(second);
                QuestAcquisitionTests.Act(game, CreatureAction.caItemDrop, second.UID);
                Reload(game);
                bag = hero.FindItem("RedBag");
                first = (Item)bag.Contents[0];
                Assert.AreSame(bag, first.Owner);
                Assert.IsTrue(hero.TakeFromBag(bag, first));
                hero.WearItem(first);
                Wait(game, 59);
                Messages(1, 0, 0);
                Wait(game, 15);
                Messages(1, 1, 0);
                Wait(game, 1);
                Assert.AreSame(first, Neck(hero, Eye, initial));
                hero.RemoveItem(first);
                second = (Item)hero.CurrentField.Items.FindByCLSID(game.FindDataEntry(Amulet).GUID);
                QuestAcquisitionTests.Act(game, CreatureAction.caItemPickup, second.UID);
                Assert.AreSame(hero, second.Owner);

                // Use the scripted handoff both ways, crossing a world save.
                var eitri = game.FindCreature(GlobalVars.cid_Eitri);
                Assert.IsTrue(hero.TransferItem(eitri, Amulet));
                Assert.AreSame(eitri, second.Owner);
                Wait(game, 1);
                Reload(game);
                eitri = game.FindCreature(GlobalVars.cid_Eitri);
                second = eitri.FindItem(Amulet);
                Assert.AreSame(eitri, second.Owner);
                Assert.IsTrue(eitri.TransferItem(hero, Amulet));
                Assert.AreSame(hero, second.Owner);
                Messages(1, 1, 1);
                hero.WearItem(second);
                Wait(game, 1);
                Messages(2, 1, 1);
                Wait(game, 74);
                Messages(2, 2, 1);
                Wait(game, 1);
                Assert.AreSame(second, Neck(hero, Eye, initial));
                Assert.AreEqual(2, QuestAcquisitionTests.CountItems(hero, Eye));
                Messages(2, 2, 2);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void Insanity_RestoringInventoryDoesNotRewindWearOrConversion()
        {
            using (new SeededEngine(94))
            using (var game = Start()) {
                var hero = game.Player;
                int initial = hero.Speed;
                var item = TestWorld.SpawnItem(hero, Amulet, 1, true);
                item.State = ItemState.is_Normal;
                hero.WearItem(item);
                int worn = hero.Speed;
                for (int i = 0; i < 224; i++) hero.DoTurn();
                hero.ProwlingBegin(EffectID.eid_Insanity);
                hero.DoTurn();
                Messages(1, 0, 0);
                hero.ProwlingEnd();
                Neck(hero, Amulet, worn);
                for (int i = 0; i < 74; i++) hero.DoTurn();
                Messages(1, 1, 0);
                hero.ProwlingBegin(EffectID.eid_Insanity);
                hero.DoTurn();
                Neck(hero, Eye, initial);
                hero.ProwlingEnd();
                hero.DoTurn();
                Neck(hero, Eye, initial);
                Messages(1, 1, 1);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }

        [Test]
        public void LegacyWearStartsAtZero_RejectWrongCountOutOfRangeAndTruncation()
        {
            using (new SeededEngine(94))
            using (var game = Start()) {
                var hero = game.Player;
                hero.WearItem(TestWorld.SpawnItem(hero, Amulet, 1, true));
                Reload(game);
                string path = NWGameSpace.GetSaveFile(NWGameSpace.SAVEFILE_PLAYER, Slot);
                using (var reader = new BinaryReader(File.OpenRead(path))) {
                    var header = new FileHeader();
                    header.Read(reader);
                    Assert.AreEqual(1, header.Version.Release);
                }
                hero.DoTurn();
                game.SaveGame(Slot);
                byte[] bytes = File.ReadAllBytes(path);
                using (var reader = new BinaryReader(File.OpenRead(path))) {
                    var header = new FileHeader();
                    header.Read(reader);
                    Assert.AreEqual(2, header.Version.Release);
                    reader.BaseStream.Seek(-6, SeekOrigin.End);
                    Assert.AreEqual(1, reader.ReadInt32());
                    Assert.AreEqual(1, reader.ReadUInt16());
                }
                foreach (int offset in new[] { 6, 2, 1 }) {
                    File.WriteAllBytes(path, bytes);
                    using (var writer = new BinaryWriter(File.OpenWrite(path))) {
                        writer.BaseStream.Seek(-offset, SeekOrigin.End);
                        if (offset == 6) writer.Write(2);
                        else if (offset == 2) writer.Write((ushort)300);
                        else writer.BaseStream.SetLength(bytes.Length - 1);
                    }
                    if (offset == 1) Assert.Throws<EndOfStreamException>(() => game.LoadGame(Slot));
                    else Assert.Throws<InvalidDataException>(() => game.LoadGame(Slot));
                }
            }
        }

        [Test]
        public void CursedQuickening_LeavesPotionSpeedAndCannotBeRemovedAsEye()
        {
            using (new SeededEngine(94))
            using (var game = Start()) {
                var hero = game.Player;
                int initial = hero.Speed;
                var item = TestWorld.SpawnItem(hero, Amulet, 1, true);
                item.State = ItemState.is_Cursed;
                hero.WearItem(item);
                for (int i = 0; i < 299; i++) hero.DoTurn();
                var potion = TestWorld.SpawnItem(hero, "Potion_Speed", 1, true);
                potion.State = ItemState.is_Normal;
                hero.UseItem(potion, null);
                Reload(game);
                var timed = hero.Effects.FindEffectByID(EffectID.eid_Speedup);
                Assert.IsNull(timed.Source);
                int duration = timed.Duration;
                Wait(game, 1);
                Assert.AreSame(timed, hero.Effects.FindEffectByID(EffectID.eid_Speedup));
                Assert.AreEqual(duration - 1, timed.Duration);
                Assert.AreEqual(initial + timed.Magnitude, hero.Speed);
                Reload(game);
                var eye = hero.FindItem(Eye);
                Assert.IsNotNull(eye);
                Assert.AreEqual(ItemState.is_Cursed, eye.State);
                hero.RemoveItem(eye);
                Assert.IsTrue(eye.InUse);
                Messages(1, 1, 1);
                LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            }
        }
    }
}
