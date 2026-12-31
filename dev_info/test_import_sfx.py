"""Synthetic pack tests. Never build in the checkout or read a player's audio."""
import contextlib
import io
import json
from pathlib import Path
import shutil
import tempfile
import unittest
from unittest.mock import patch

import import_sfx
import play_session
import sfx_pack


class LocalEffects(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name) / "game"
        self.root.mkdir()
        self.pack = self.root.parent / "local pack"
        self.pack.mkdir()
        self.out = self.root / "sfx"
        dev = sfx_pack.dev_info_dir()
        local = self.root / "dev_info"
        self.masters = local / "sfx-src"
        self.masters.mkdir(parents=True)
        for name in ("ui_negative", "ui_click", "ui_self", "ui_system", "item_generic",
                     "combat_move", "song_menu"):
            shutil.copyfile(dev / "sfx-src" / (name + ".ogg"), self.masters / (name + ".ogg"))
        shutil.copyfile(dev / "sfx-manifest.json", local / "sfx-manifest.json")
        directory = patch.object(sfx_pack, "dev_info_dir", return_value=local)
        directory.start()
        self.addCleanup(directory.stop)
        self.targets = {"pack.ogg", "items/Potion_Use.ogg", "creatures/Warrior_Move.ogg",
                        "songs/intro.ogg"}
        scanner = patch.object(sfx_pack, "enumerate_targets", return_value=self.targets)
        scanner.start()
        self.addCleanup(scanner.stop)

    def clip(self, rel, master="ui_negative.ogg"):
        path = self.pack / rel
        path.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(self.masters / master, path)
        return path

    def preview(self, apply=False):
        with contextlib.redirect_stdout(io.StringIO()) as log:
            import_sfx.run(self.root, self.pack, apply)
        return log.getvalue()

    def test_preview_partial_import_and_repeat(self):
        clip = self.clip("pack.ogg")
        self.clip("songs/intro.ogg")
        self.clip("extra.ogg")
        notice = self.pack / "README.md"
        notice.write_text("Local notice")
        before = clip.read_bytes()
        log = self.preview()
        self.assertIn("exact=1 missing=2 skipped=3 conflict=0", log)
        self.assertIn("missing   'items/Potion_Use.ogg'", log)
        self.assertFalse(self.out.exists())
        self.preview(True)
        dest = self.out / clip.name
        self.assertEqual(dest.read_bytes(), before)
        self.assertFalse(dest.is_symlink())
        self.assertFalse((self.out / "songs").exists())
        self.assertFalse((self.out / "extra.ogg").exists())
        self.assertEqual((self.out / "items/Potion_Use.ogg").resolve(),
                         self.masters / "item_generic.ogg")
        self.assertEqual((self.out / "creatures/Warrior_Move.ogg").resolve(),
                         self.masters / "combat_move.ogg")
        inode = dest.stat().st_ino
        self.assertIn("unchanged=1", self.preview(True))
        self.assertEqual(dest.stat().st_ino, inode)
        record, = self.out.glob(".import-*.json")
        data = json.loads(record.read_text())
        self.assertEqual(data["README.md"], notice.read_text())
        self.assertEqual(data["planned_sha256"], {"pack.ogg": import_sfx.digest(clip)})
        self.assertEqual(clip.read_bytes(), before)
        clip.write_bytes((self.masters / "ui_click.ogg").read_bytes())
        self.assertIn("conflict=1", self.preview(True))
        self.assertEqual(dest.read_bytes(), before)

    def test_empty_then_populated_replaces_only_generated_link(self):
        self.preview(True)
        dest = self.out / "pack.ogg"
        master = dest.resolve()
        before = master.read_bytes()
        self.assertTrue(dest.is_symlink())
        clip = self.clip("pack.ogg")
        self.preview(True)
        self.assertEqual(dest.read_bytes(), clip.read_bytes())
        self.assertEqual(master.read_bytes(), before)

    def test_bad_header_case_mismatch_and_ambiguity_fall_back(self):
        self.clip("pack.ogg")
        self.clip("PACK.OGG")
        self.clip("Items/Potion_Use.ogg")
        self.clip("creatures/Warrior_Move.ogg").write_bytes(b"OggS")
        log = self.preview(True)
        self.assertIn("exact=0 missing=3 skipped=2 conflict=2", log)
        self.assertIn("expected items/Potion_Use.ogg", log)
        files = list(self.out.rglob("*.ogg"))
        self.assertEqual(3, len(files))
        self.assertTrue(all(p.is_symlink() for p in files))

    def test_keep_custom_files_music_and_links(self):
        self.clip("pack.ogg")
        self.clip("items/Potion_Use.ogg")
        self.clip("songs/intro.ogg")
        (self.out / "songs").mkdir(parents=True)
        song = self.out / "songs/intro.ogg"
        song.write_bytes(b"user music")
        (self.out / "pack.ogg").write_bytes(b"user effect")
        (self.out / "items").mkdir()
        link = self.out / "items/Potion_Use.ogg"
        link.symlink_to("unavailable")
        self.assertIn("conflict=2", self.preview(True))
        self.assertEqual(link.readlink(), Path("unavailable"))
        self.assertEqual(song.read_bytes(), b"user music")
        self.assertEqual((self.out / "pack.ogg").read_bytes(), b"user effect")

    def test_reject_overlap_invalid_paths_and_destination_links(self):
        for source in (self.pack / "missing", self.clip("file"), self.root.parent,
                       self.root, self.out, self.out / "input"):
            with self.subTest(source=source), self.assertRaises((OSError, ValueError)):
                import_sfx.run(self.root, source, True)
        self.out.symlink_to(self.pack)
        with self.assertRaises(ValueError):
            self.preview(True)
        self.out.unlink()
        self.out.mkdir()
        (self.out / "items").symlink_to(self.pack)
        with self.assertRaises(ValueError):
            self.preview(True)
        self.assertFalse((self.pack / "Potion_Use.ogg").exists())

    def test_skip_source_links_and_refuse_traversal(self):
        (self.pack / "pack.ogg").symlink_to(self.masters / "ui_self.ogg")
        (self.pack / "items").symlink_to(self.masters)
        self.assertIn("exact=0 missing=3 skipped=2", self.preview())
        self.targets.add("items/../../outside.ogg")
        with self.assertRaises(ValueError):
            self.preview(True)
        self.assertFalse(self.out.exists())

    def test_reject_nested_targets_before_following_a_linked_ancestor(self):
        self.out.mkdir()
        (self.out / "items").symlink_to(self.pack)
        self.targets.clear()
        self.targets.add("items/deeper/test.ogg")
        with self.assertRaises(ValueError):
            self.preview(True)
        with contextlib.redirect_stderr(io.StringIO()):
            self.assertEqual(sfx_pack.build_pack(self.root, False, False), 1)
        self.assertEqual(list(self.pack.iterdir()), [])

    def test_private_effects_use_regular_clips_and_keep_notice(self):
        self.clip("pack.ogg")
        self.clip("items/Potion_Use.ogg")
        self.clip("songs/intro.ogg")
        (self.pack / "README.md").write_bytes(b"notice")
        (self.pack / ".import-local.json").write_text("private")
        (self.pack / "creatures").symlink_to(self.masters)
        (self.pack / "map.ogg").symlink_to(self.masters / "ui_self.ogg")
        play_session.stage_effects(self.pack, self.out)
        self.assertEqual(sorted(p.relative_to(self.out).as_posix() for p in self.out.rglob("*")),
                         ["README.md", "items", "items/Potion_Use.ogg", "pack.ogg"])
        self.assertEqual((self.out / "README.md").read_bytes(), b"notice")
        self.assertEqual((self.out / "pack.ogg").read_bytes(), (self.pack / "pack.ogg").read_bytes())
        linked = self.root / "link"
        linked.symlink_to(self.pack)
        play_session.stage_effects(linked, self.root / "other")
        self.assertFalse((self.root / "other").exists())

    def test_force_and_copy_never_replace_supplied_effects_or_links(self):
        self.out.mkdir()
        (self.out / "README.md").write_bytes(b"notice")
        (self.out / "pack.ogg").write_bytes(b"supplied")
        (self.out / "items").symlink_to(self.pack)
        (self.out / "creatures").mkdir()
        broken = self.out / "creatures/Warrior_Move.ogg"
        broken.symlink_to("missing")
        for copy in (True, False):
            with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
                self.assertEqual(sfx_pack.build_pack(self.root, True, copy), 0)
            self.assertEqual((self.out / "pack.ogg").read_bytes(), b"supplied")
            self.assertEqual((self.out / "README.md").read_bytes(), b"notice")
            self.assertEqual(list(self.pack.iterdir()), [])
            self.assertEqual(broken.readlink(), Path("missing"))
            self.assertTrue((self.out / "songs/intro.ogg").is_file())

    def test_generator_fills_partial_tree_without_clobbering_import(self):
        clip = self.clip("pack.ogg")
        self.preview(True)
        for copy in (False, True):
            with contextlib.redirect_stdout(io.StringIO()):
                self.assertEqual(sfx_pack.build_pack(self.root, False, copy), 0)
            self.assertEqual((self.out / clip.name).read_bytes(), clip.read_bytes())
            self.assertTrue((self.out / "songs/intro.ogg").is_file())


if __name__ == "__main__":
    unittest.main()
