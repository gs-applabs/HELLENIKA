import copy
import hashlib
import json
import tempfile
import unittest
import zipfile
from pathlib import Path
from english_overlay import active_rows, git_blob, merge_views, apply_section_notes


class EnglishOverlayTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.base = self.root / "base.zip"
        self.catalog = {"works":[{"id":"w","bundle":"b","translationCoverage":{"en":{"total":1,"translated":0}}}]}
        self.ed = {"sections":[{"ref":"1","label":"L","grc":"λόγος"}],"views":{"en":[{"ref":"1","en":"","legacy":"keep"}]},"directGreek":{"sections":{"1":[{"text":"λόγος"}]}}}
        with zipfile.ZipFile(self.base,"w") as z:
            z.writestr("editions/b.json",json.dumps(self.ed))
        self.pack = {"format":"HELLENIKA English integration candidate v1","status":"AI_REVIEWED_DRAFT_NOT_RUNTIME_ACTIVATED","base_corpus_sha256":"base","pass":"test","expected_new_en":1,"works":[{"work_id":"w","bundle":"b","expected_total":1,"expected_base_en":0,"entries":[{"ref":"1","label":"L","source_grc_sha256":hashlib.sha256("λόγος".encode()).hexdigest(),"source_language":"grc","english":"word","editorial_note":"note","requires_philological_review":True,"publication_ready":False}]}]}
        self.index = {"format":"HELLENIKA active English overlay index v1","status":"ACTIVE_DRAFTS_INDEPENDENT_REVIEW_PENDING","base_corpus_sha256":"base","expected_new_en":1,"packages":[{"file":"p.json","git_blob":"","new_en":1}]}

    def write(self):
        raw = json.dumps(self.pack).encode()
        (self.root/"p.json").write_bytes(raw)
        self.index["packages"][0]["git_blob"] = git_blob(raw)
        (self.root/"index.json").write_text(json.dumps(self.index))

    def load(self):
        with zipfile.ZipFile(self.base) as z:
            return active_rows(z,self.catalog,"base",self.root/"index.json",self.root)

    def test_merge_and_draft(self):
        self.write()
        rows = self.load()
        ed = copy.deepcopy(self.ed)
        merge_views(ed, rows["w"])
        self.assertEqual(ed["sections"],self.ed["sections"])
        self.assertEqual(ed["directGreek"],self.ed["directGreek"])
        self.assertEqual(ed["views"]["en"][0]["legacy"],"keep")
        self.assertEqual(ed["views"]["en"][0]["en"],"word")
        self.assertTrue(ed["views"]["en"][0]["requires_philological_review"])
        with self.assertRaises(ValueError):
            merge_views(ed,rows["w"])

    def test_bilingual_apparatus(self):
        self.write()
        rows = self.load()
        fingerprint = self.pack["works"][0]["entries"][0]["source_grc_sha256"]
        bindings = {("w", "1"): ("L", fingerprint)}
        doc = {"entries": {"w": {"section_notes": [{"ref": "1", "label": "L",
            "source_grc_sha256": fingerprint, "el": "Σημείωση", "en": "Note",
            "status": "AI_EDITORIAL_REVIEWED_INDEPENDENT_REVIEW_PENDING"}]}}}
        apply_section_notes(rows, bindings, [doc])
        self.assertEqual(rows["w"]["1"]["editorial_note"], "Ελληνικά: Σημείωση\n\nEnglish: Note")
        with self.assertRaises(ValueError):
            apply_section_notes(rows, bindings, [doc, doc])
        doc["entries"]["w"]["section_notes"][0]["source_grc_sha256"] = "bad"
        with self.assertRaises(ValueError):
            apply_section_notes(rows, bindings, [doc])

    def test_mixed_base_and_overlay_apparatus(self):
        rows = {"w": {"2": {"editorial_note": "old"}}}
        bindings = {("w", "1"): ("L1", "hash1"), ("w", "2"): ("L2", "hash2")}
        def note(ref):
            return {"ref": ref, "label": "L" + ref, "source_grc_sha256": "hash" + ref,
                    "el": "Σημείωση", "en": "Note", "status": "AI_EDITORIAL_REVIEWED_INDEPENDENT_REVIEW_PENDING"}
        doc = {"entries": {"w": {"section_notes": [note("1"), note("2")]}}}
        apply_section_notes(rows, bindings, [doc])
        self.assertEqual(set(rows["w"]), {"2"})
        self.assertEqual(rows["w"]["2"]["editorial_note"], "Ελληνικά: Σημείωση\n\nEnglish: Note")
        for invalid in ([note("1")], [note("1"), note("2"), note("3")],
                        [note("2"), note("2")]):
            with self.assertRaises(ValueError):
                apply_section_notes(rows, bindings, [{"entries": {"w": {"section_notes": invalid}}}])

    def test_bad_blob(self):
        self.write()
        (self.root/"p.json").write_bytes(b"tampered")
        with self.assertRaises(ValueError):
            self.load()

    def test_wrong_source(self):
        self.pack["works"][0]["entries"][0]["source_grc_sha256"]="bad"
        self.write()
        with self.assertRaises(ValueError):
            self.load()

    def test_duplicate(self):
        self.pack["works"].append(copy.deepcopy(self.pack["works"][0]))
        self.write()
        with self.assertRaises(ValueError):
            self.load()

    def test_bad_count(self):
        self.index["expected_new_en"]=2
        self.write()
        with self.assertRaises(ValueError):
            self.load()

    def test_publication_not_certified(self):
        self.pack["works"][0]["entries"][0]["publication_ready"]=True
        self.write()
        with self.assertRaises(ValueError):
            self.load()


    def test_historical_source_attribution(self):
        e = self.pack["works"][0]["entries"][0]
        e["source_provenance"] = {"kind": "historical_translation", "translator": "Jebb",
            "credit": "Jebb / Perseus Digital Library", "source_url": "https://example.org/source",
            "source_blob": "a" * 40, "source_card": "1", "license": "CC BY-SA 4.0",
            "license_url": "https://creativecommons.org/licenses/by-sa/4.0/", "alignment": "exact card"}
        self.write()
        row = self.load()["w"]["1"]
        self.assertIn("Jebb / Perseus Digital Library", row["source"])
        self.assertIn("CC BY-SA 4.0", row["source"])
        self.assertEqual(row["status"], "HISTORICAL_TRANSLATION_REVIEW_PENDING")
        self.assertEqual(row["source_provenance"], e["source_provenance"])
        del e["source_provenance"]["license"]
        self.write()
        with self.assertRaises(ValueError):
            self.load()


class EmbeddedPackageTests(unittest.TestCase):
    def test_every_indexed_package_is_embedded(self):
        root = Path(__file__).resolve().parents[1]
        index = json.loads((root/"data/english-overlays/index.json").read_text(encoding="utf-8"))
        project = "".join((root/name).read_text(encoding="utf-8-sig") for name in
                          ("Hellenika.Desktop.Wpf/Hellenika.Desktop.Wpf.csproj", "Hellenika.Content.props") if (root/name).exists())
        missing = [p["file"] for p in index["packages"]
                   if f'"Hellenika.Translations.English.Packages.{p["file"]}"' not in project]
        self.assertEqual([], missing)


if __name__ == "__main__":
    unittest.main()
