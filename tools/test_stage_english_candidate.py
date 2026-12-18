import copy
import hashlib
import json
from pathlib import Path
import tempfile
import unittest
import zipfile
from stage_english_candidate import digest, stage


class StageTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.base = Path(self.tmp.name) / "base.zip"
        self.out = Path(self.tmp.name) / "out.zip"
        self.ed = {"sections": [{"ref": "1", "label": "L", "grc": "λόγος"}], "directGreek": {"sections": {"1": [{"text": "λόγος"}]}}, "views": {"other": []}}
        self.catalog = {"works": [{"id": "w", "bundle": "b", "translationCoverage": {"el": {"total": 1, "translated": 1}, "en": {"total": 1, "translated": 0}}, "fullTranslation": {"el": True, "en": False}}]}
        with zipfile.ZipFile(self.base, "w") as z:
            z.writestr("catalog.json", json.dumps(self.catalog))
            z.writestr("editions/b.json", json.dumps(self.ed))
            z.writestr("art/image.bin", b"unchanged")
        self.pack = {"format": "HELLENIKA English integration candidate v1", "status": "AI_REVIEWED_DRAFT_NOT_RUNTIME_ACTIVATED", "pass": "test", "base_corpus_sha256": digest(self.base), "expected_new_en": 1, "works": [{"work_id": "w", "bundle": "b", "expected_total": 1, "expected_base_en": 0, "entries": [{"ref": "1", "label": "L", "source_grc_sha256": hashlib.sha256("λόγος".encode()).hexdigest(), "source_language": "grc", "english": "word", "editorial_note": "Synthetic draft for staging verification.", "requires_philological_review": True, "publication_ready": False}]}]}

    def test_verify_and_stage(self):
        self.assertEqual(stage(self.base, self.pack)["new_en"], 1)
        self.assertFalse(self.out.exists())
        self.assertEqual(stage(self.base, self.pack, self.out)["new_en"], 1)
        self.assertEqual(digest(self.base), self.pack["base_corpus_sha256"])
        with zipfile.ZipFile(self.out) as z:
            ed = json.loads(z.read("editions/b.json"))
            self.assertEqual(ed["sections"], self.ed["sections"])
            self.assertEqual(ed["directGreek"], self.ed["directGreek"])
            self.assertEqual(ed["views"]["other"], [])
            self.assertTrue(ed["views"]["en"][0]["requires_philological_review"])
            self.assertEqual(ed["views"]["en"][0]["editorial_note"], "Synthetic draft for staging verification.")
            self.assertEqual(z.read("art/image.bin"), b"unchanged")
            w = json.loads(z.read("catalog.json"))["works"][0]
            self.assertEqual(w["translationCoverage"]["el"], self.catalog["works"][0]["translationCoverage"]["el"])
            self.assertEqual(w["translationCoverage"]["en"]["translated"], 1)

    def test_bad_hash(self):
        self.pack["works"][0]["entries"][0]["source_grc_sha256"] = "0" * 64
        with self.assertRaises(ValueError):
            stage(self.base, self.pack, self.out)
        self.assertFalse(self.out.exists())

    def test_duplicate(self):
        rows = self.pack["works"][0]["entries"]
        rows.append(copy.deepcopy(rows[0]))
        with self.assertRaises(ValueError):
            stage(self.base, self.pack, self.out)
        self.assertFalse(self.out.exists())

    def test_no_overwrite(self):
        self.out.write_bytes(b"existing")
        with self.assertRaises(ValueError):
            stage(self.base, self.pack, self.out)
        self.assertEqual(self.out.read_bytes(), b"existing")

    def test_wrong_base(self):
        self.pack["base_corpus_sha256"] = "0" * 64
        with self.assertRaises(ValueError):
            stage(self.base, self.pack, self.out)

    def test_no_publication_flag(self):
        self.pack["works"][0]["entries"][0]["publication_ready"] = True
        with self.assertRaises(ValueError):
            stage(self.base, self.pack, self.out)


if __name__ == "__main__":
    unittest.main()
