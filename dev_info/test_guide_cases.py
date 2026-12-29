"""Run with python3 -B dev_info/test_guide_cases.py."""
from contextlib import redirect_stdout
from io import StringIO
import unittest

from guide_cases import DEV, parse, registered, report


class GuideTests(unittest.TestCase):
    row = "| MIX-01 | 31-32,42 | remedies alchemy | Compare costs. | Kit.Mix |"
    known = {"Kit.Mix"}

    def test_current_register(self):
        rows = parse((DEV / "guide-cases.md").read_text(), *registered())
        self.assertTrue(any(row.automated for row in rows))
        self.assertTrue(any(not row.automated for row in rows))

    def test_invalid_links_and_duplicates(self):
        for bad in ("| MIX-01 |", self.row.replace("31-32", "32-31"),
                    self.row.replace("42", "65"), self.row.replace("Kit.Mix", "Kit.Drink"),
                    self.row + "\n" + self.row.replace("MIX-01", "MIX-02"),
                    self.row + "\n" + self.row.replace("Kit.Mix", "Next")):
            with self.subTest(bad=bad), self.assertRaises(ValueError):
                parse(bad, self.known, set())
        with self.assertRaises(ValueError):
            parse(self.row.replace("Kit.Mix", "Compare #101"), self.known, self.known)

    def test_report_requires_exact_evidence_and_counts_once(self):
        rows = parse(self.row, self.known, self.known)
        with redirect_stdout(StringIO()) as output:
            self.assertEqual(0, report(rows, "OK  Kit.Mix\nOK  Kit.Mix\n"))
        self.assertIn("1/1 selected methods passed", output.getvalue())
        for log in ("", "OK  Kit.MixMore", "FAIL Kit.Mix: error\nOK  Kit.Mix"):
            with self.subTest(log=log), redirect_stdout(StringIO()):
                self.assertEqual(1, report(rows, log))


if __name__ == "__main__":
    unittest.main()
