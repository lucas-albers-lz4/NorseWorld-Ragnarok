using System;
using System.Reflection;
using NUnit.Framework;
using NWR.Game;
using NWR.Game.Types;
using NWR.GUI;
using ZRLib.Engine;

namespace NWR.Tests.Integration
{
    [TestFixture]
    public class VerticalTravelControlsTests
    {
        private static readonly Func<Keys, ShiftStates, bool, EventID> ResolveEvent =
            (Func<Keys, ShiftStates, bool, EventID>)Delegate.CreateDelegate(
                typeof(Func<Keys, ShiftStates, bool, EventID>),
                typeof(NWMainWindow).GetMethod("ResolveUserActionEvent", BindingFlags.Static | BindingFlags.NonPublic));

        private static readonly Func<UserAction, HotKey> DisplayedHotKey =
            (Func<UserAction, HotKey>)Delegate.CreateDelegate(typeof(Func<UserAction, HotKey>),
                typeof(NWMainWindow).GetMethod("GetDisplayedUserHotKey", BindingFlags.Static | BindingFlags.NonPublic));

        private static void CheckKey(string key, EventID expected, bool pendingToolUse = false)
        {
            var hotKey = BaseMainWindow.TextToHotKey(key);
            Assert.AreEqual(expected, ResolveEvent(hotKey.Key, hotKey.Shift, pendingToolUse), key);
        }

        private static void WithBinding(UserAction action, string key, Action check)
        {
            var control = StaticData.dbUserActions[(int)action];
            var original = control.HotKey;
            try {
                control.HotKey = BaseMainWindow.TextToHotKey(key);
                check();
            } finally {
                control.HotKey = original;
            }
        }

        [Test]
        public void DefaultUpUsesPageUpAndPeriodStillWaits()
        {
            CheckKey(".", EventID.event_Wait);
            CheckKey("PgUp", EventID.event_PlayerMoveUp);
        }

        [Test]
        public void DefaultDownUsesPageDownAndCommaStillPicksUp()
        {
            CheckKey(",", EventID.event_PickupAll);
            CheckKey("PgDn", EventID.event_PlayerMoveDown);
        }

        [Test]
        public void SavedLegacyBindingsStillProvideOrdinaryTravel()
        {
            WithBinding(UserAction.uaMoveUp, ".", () => CheckKey("PgUp", EventID.event_PlayerMoveUp));
            WithBinding(UserAction.uaMoveDown, ",", () => CheckKey("PgDn", EventID.event_PlayerMoveDown));
        }

        [Test]
        public void TravelAliasesRequireUnmodifiedKeysAndStayOutOfToolAiming()
        {
            CheckKey("Shift+PgUp", EventID.event_Nothing);
            CheckKey("Ctrl+PgDn", EventID.event_Nothing);
            CheckKey("Ctrl+NumPad8", EventID.event_PlayerMoveN);
            CheckKey("PgUp", EventID.event_Nothing, true);
            CheckKey("PgDn", EventID.event_Nothing, true);
            CheckKey(".", EventID.event_PlayerMoveUp, true);
            CheckKey(",", EventID.event_PlayerMoveDown, true);
        }

        [Test]
        public void CustomVerticalBindingsControlBothTravelAndToolAiming()
        {
            WithBinding(UserAction.uaMoveUp, "U", () => {
                CheckKey("U", EventID.event_PlayerMoveUp);
                CheckKey("U", EventID.event_PlayerMoveUp, true);
                CheckKey("PgUp", EventID.event_Nothing);
                CheckKey(".", EventID.event_Nothing, true);
            });
            WithBinding(UserAction.uaMoveDown, "D", () => {
                CheckKey("D", EventID.event_PlayerMoveDown);
                CheckKey("D", EventID.event_PlayerMoveDown, true);
                CheckKey("PgDn", EventID.event_Nothing);
                CheckKey(",", EventID.event_Nothing, true);
            });
            WithBinding(UserAction.uaMoveDown, "", () => CheckKey("PgDn", EventID.event_Nothing));
        }

        [Test]
        public void AssignedPageKeysKeepTheirConfiguredActions()
        {
            WithBinding(UserAction.uaJournal, "PgUp", () => CheckKey("PgUp", EventID.event_Journal));
            WithBinding(UserAction.uaMoveN, "PgDn", () => CheckKey("PgDn", EventID.event_PlayerMoveN));
        }

        [Test]
        public void OptionsShowTheActiveTravelAliasOrConfiguredBinding()
        {
            Assert.AreEqual("PgUp", BaseMainWindow.HotKeyToText(DisplayedHotKey(UserAction.uaMoveUp)));
            Assert.AreEqual("PgDn", BaseMainWindow.HotKeyToText(DisplayedHotKey(UserAction.uaMoveDown)));
            WithBinding(UserAction.uaJournal, "PgUp", () => {
                Assert.AreEqual(".", BaseMainWindow.HotKeyToText(DisplayedHotKey(UserAction.uaMoveUp)));
            });
            WithBinding(UserAction.uaMoveDown, "D", () => {
                Assert.AreEqual("D", BaseMainWindow.HotKeyToText(DisplayedHotKey(UserAction.uaMoveDown)));
            });
        }

        [Test]
        public void PunctuationTravelsWhenWaitOrPickupMovesAway()
        {
            WithBinding(UserAction.uaWait, "W", () => {
                CheckKey("W", EventID.event_Wait);
                CheckKey(".", EventID.event_PlayerMoveUp);
                CheckKey("PgUp", EventID.event_Nothing);
            });
            WithBinding(UserAction.uaPickupAll, "G", () => {
                CheckKey("G", EventID.event_PickupAll);
                CheckKey(",", EventID.event_PlayerMoveDown);
                CheckKey("PgDn", EventID.event_Nothing);
            });
        }
    }
}
