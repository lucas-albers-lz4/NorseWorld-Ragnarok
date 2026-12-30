"""Runtime selection and isolation checks without an installed SDK."""
import argparse
import os
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

import net11
import play_session
import sfx_pack


class RuntimeTests(unittest.TestCase):
    @patch.dict(os.environ, {"_NWR_NET11_BIN": ""})
    def test_default_uses_dotnet_for_both_drivers(self):
        self.assertEqual(play_session.LAUNCHER, "./play-cs.sh")
        self.assertEqual(net11.test_command(), ["dotnet", "NWR.Tests.dll"])

    @patch.dict(os.environ)
    def test_build_once_then_stage_independent_copies(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            output = root / "net11"
            output.mkdir()
            (output / "NWR.dll").write_bytes(b"original")
            with patch("net11.build", return_value=output) as build:
                net11.enable(root)
                self.assertEqual(play_session.LAUNCHER, "./play-cs.sh")
                self.assertEqual(net11.test_command(), ["dotnet", "NWR.Tests.dll"])
                net11.stage(root / "first")
                (root / "first/NWR.dll").write_bytes(b"changed")
                net11.stage(root / "second")
                self.assertEqual((root / "second/NWR.dll").read_bytes(), b"original")
                build.assert_called_once_with(root)

    @patch.dict(os.environ)
    def test_private_game_has_inputs_for_inventory_sound(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            output = root / "build"
            output.mkdir()
            os.environ["_NWR_NET11_BIN"] = str(output)
            with patch("play_session.tempfile.mkdtemp", return_value=str(root / "session")):
                game = play_session.prepare(argparse.Namespace(fixture=None, checkpoint=None))
            self.assertIn("pack.ogg", sfx_pack.enumerate_targets(game))
            self.assertTrue((game / "dev_info/dotnet-env.sh").is_file())
            self.assertFalse((game / "dev_info/net11.py").exists())
