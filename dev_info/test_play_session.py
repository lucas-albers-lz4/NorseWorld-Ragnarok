"""Run with python3 -B -m unittest discover -s dev_info -p test_play_session.py."""
from contextlib import ExitStack
from pathlib import Path
import subprocess
import tempfile
import unittest
from unittest.mock import Mock, patch

from play_session import Driver


READY = "NWMainWindow.AppCreate(): ready\n"


class DriverStartupTests(unittest.TestCase):
    def setUp(self):
        stack = ExitStack()
        self.addCleanup(stack.close)
        folder = stack.enter_context(tempfile.TemporaryDirectory())
        self.driver = Driver()
        self.driver.folder = Path(folder)
        self.driver.log = self.driver.folder / "Ragnarok.log"
        self.console = self.driver.folder / "console.log"
        self.console.write_text("previous output\n")
        self.game = Mock(pid=42)
        self.game.poll.return_value = None
        self.launch = stack.enter_context(patch("play_session.subprocess.Popen", return_value=self.game))
        self.xdo = stack.enter_context(patch("play_session.subprocess.run"))
        self.clock = stack.enter_context(patch("play_session.time"))
        self.clock.monotonic.side_effect = range(200)

    def ready(self, _):
        with self.driver.log.open("a") as log:
            log.write(READY)

    def test_transient_window_before_menu_is_never_selected(self):
        def xdotool(command, **kwargs):
            if command[1] == "search":
                window = "4194312" if self.driver.log.exists() else "4194306"
                return subprocess.CompletedProcess(command, 0, window + "\n")
            if command == ["xdotool", "windowfocus", "4194306"]:
                raise subprocess.CalledProcessError(1, command, stderr="BadWindow")

        self.clock.sleep.side_effect = self.ready
        self.xdo.side_effect = xdotool
        self.driver.start()
        self.assertEqual("4194312", self.driver.window)
        self.assertEqual([["xdotool", "search", "--onlyvisible", "--pid", "42"],
                          ["xdotool", "windowfocus", "4194312"]],
                         [call.args[0] for call in self.xdo.call_args_list])

    def test_relaunch_needs_new_marker_and_current_pid(self):
        self.driver.log.write_text(READY)
        self.driver.process = Mock(pid=41)
        self.driver.process.poll.return_value = None
        self.driver.process.wait.return_value = 0
        self.driver.window = "100"

        def xdotool(command, **kwargs):
            if command[1] == "search":
                self.assertEqual(READY * 2, self.driver.read_log())
                self.assertEqual(["--pid", "42"], command[-2:])
                return subprocess.CompletedProcess(command, 0, "101\n")

        self.clock.sleep.side_effect = lambda delay: self.ready(delay) if self.launch.called else None
        self.xdo.side_effect = xdotool
        self.driver.command("relaunch", False)
        self.assertEqual("101", self.driver.window)
        self.assertEqual(["xdotool", "windowfocus", "101"], self.xdo.call_args.args[0])

    def test_exit_during_startup_keeps_diagnostics(self):
        self.game.poll.side_effect = [None, 17]
        with self.assertRaises(RuntimeError) as error:
            self.driver.start()
        self.assertIn("Game exited (17)", str(error.exception))
        self.assertIn(str(self.console), str(error.exception))
        self.assertEqual("previous output\n", self.console.read_text())
        self.xdo.assert_not_called()

    def test_missing_marker_times_out_before_search(self):
        self.driver.log.write_text(READY + "initializing\n")
        with self.assertRaisesRegex(RuntimeError, "Timed out waiting for startup menu") as error:
            self.driver.start()
        self.assertIn(str(self.driver.folder), str(error.exception))
        self.assertEqual(READY + "initializing\n", self.driver.read_log())
        self.xdo.assert_not_called()

    def test_missing_window_times_out_after_ready(self):
        self.clock.sleep.side_effect = self.ready
        self.xdo.return_value = subprocess.CompletedProcess([], 1, "")
        with self.assertRaisesRegex(RuntimeError, "Timed out waiting for SDL window"):
            self.driver.start()
        self.assertGreater(self.xdo.call_count, 1)
        for call in self.xdo.call_args_list:
            self.assertEqual("search", call.args[0][1])
            self.assertGreater(call.kwargs["timeout"], 0)


if __name__ == "__main__":
    unittest.main()
