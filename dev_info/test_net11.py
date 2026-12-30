"""Runtime selection and isolation checks without an installed SDK."""
import os
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

import net11
import play_session


class RuntimeTests(unittest.TestCase):
    @patch.dict(os.environ, {"_NWR_NET11_BIN": ""})
    def test_default_uses_mono_for_both_drivers(self):
        self.assertEqual(play_session.launcher(), "./play-cs.sh")
        self.assertEqual(net11.test_command(), ["mono", "NWR.Tests.exe"])

    @patch.dict(os.environ)
    def test_build_once_then_stage_independent_copies(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            output = root / "net11"
            output.mkdir()
            (output / "NWR.dll").write_bytes(b"original")
            with patch("net11.build", return_value=output) as build:
                net11.enable(root)
                self.assertEqual(play_session.launcher(), "./project/net11/play.sh")
                self.assertEqual(net11.test_command(), ["dotnet", "NWR.Tests.dll"])
                net11.stage(root / "first")
                (root / "first/NWR.dll").write_bytes(b"changed")
                net11.stage(root / "second")
                self.assertEqual((root / "second/NWR.dll").read_bytes(), b"original")
                build.assert_called_once_with(root)
