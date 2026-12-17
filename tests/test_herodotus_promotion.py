#!/usr/bin/env python3
"""Regression checks for source-bound Herodotus promotion."""
import hashlib
import json
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))
import audit_herodotus_chapter_alignment as audit
from promote_herodotus_candidates import select_entries

class HerodotusPromotionTest(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.path = self.root / "data/herodotus-editorial-reviews/HER-999-test-sections-001-002-el.json"
        self.path.parent.mkdir(parents=True)
        self.source = {"4.1.1": {"grc": "λόγος  ἀληθής", "label": "Ενότητα 4.1.1"},
                       "4.1.2": {"grc": "ἄλλος λόγος", "label": "Ενότητα 4.1.2"}}
        self.rows = [{"ref": "4.1.1", "source_grc": "λόγος ἀληθής",
                      "modern_greek": "Αληθινός λόγος.", "requires_philological_review": False},
                     {"ref": "4.1.2", "modern_greek": "Περίληψη.",
                      "rendering_status": "ABRIDGED_SUMMARY_REVIEW_REQUIRED"}]
        self.write_rows()

    def write_rows(self):
        self.path.write_text(json.dumps({"format": "HELLENIKA Herodotus section candidate v1",
            "work_id": "elu-aa", "language": "el", "entry_count": len(self.rows),
            "entries": self.rows}, ensure_ascii=False), encoding="utf-8")

    def get_audit(self, indexed=None):
        with patch.object(audit, "ROOT", self.root):
            return audit.audit_section_candidates(self.source, indexed or set())

    def test_only_complete_source_bound_section_promoted(self):
        groups = self.get_audit()
        entries, residuals, packages = select_entries(self.source, set(), groups, self.root)
        self.assertEqual([e["ref"] for e in entries], ["4.1.1"])
        self.assertEqual(entries[0]["source_grc_sha256"],
            hashlib.sha256(self.source["4.1.1"]["grc"].encode("utf-8")).hexdigest())
        self.assertEqual(entries[0]["review_status"], "SELF_REVIEWED")
        self.assertEqual(residuals[0]["status"], "ABRIDGED_NOT_ADMISSIBLE")
        self.assertEqual(sum(packages.values()), 1)

    def test_indexed_section_not_readded(self):
        groups = self.get_audit({"4.1.1"})
        entries, _, _ = select_entries(self.source, {"4.1.1"}, groups, self.root)
        self.assertEqual(entries, [])

    def test_changed_source_rejected_after_audit(self):
        groups = self.get_audit()
        self.rows[0]["source_grc"] = "λόγος ψευδής"
        self.write_rows()
        with self.assertRaises(ValueError):
            select_entries(self.source, set(), groups, self.root)

    def test_unmarked_missing_source_fails(self):
        del self.rows[1]["rendering_status"]
        self.write_rows()
        with self.assertRaises(ValueError):
            self.get_audit()

if __name__ == "__main__":
    unittest.main()
