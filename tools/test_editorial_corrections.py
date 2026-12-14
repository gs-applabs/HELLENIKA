"""Synthetic tests for the editorial overlay; no corpus or Windows required."""
import copy
import unittest
from apply_translation_deltas import apply_editorial_corrections

class EditorialOverlayTest(unittest.TestCase):
    def setUp(self):
        self.ed = {"edition": {"directGreek": {"sections": {"1": [{"text": "old", "requires_philological_review": True}]}}}}
        self.bind = {("work","1"): ("edition","label","hash",123,"blob")}
        self.entry = dict(work_id="work", ref="1", label="label", source_grc_sha256="hash", delta_pass=123,
                          delta_git_blob="blob", original_el="old", revised_el="new")
        self.doc = dict(format="HELLENIKA editorial correction overlay v1", status="AI_REVIEWED_DRAFT",
                        base_corpus_sha256="base", entries=[self.entry])
    def test_corrected_without_certification(self):
        self.assertEqual(apply_editorial_corrections(self.ed,self.bind,[self.doc],"base"),1)
        self.assertEqual(self.ed["edition"]["directGreek"]["sections"]["1"][0],
                         {"text":"new","requires_philological_review":True})
    def test_reject_stale_duplicate_or_wrong_anchor_atomically(self):
        for field,value in [("original_el","stale"),("delta_git_blob","bad"),("source_grc_sha256","bad"),
                            ("label","bad"),("delta_pass",124),("ref","2"),("revised_el"," ")]:
            bad = copy.deepcopy(self.doc); bad["entries"][0][field] = value
            before = copy.deepcopy(self.ed)
            with self.assertRaises(ValueError):
                apply_editorial_corrections(self.ed,self.bind,[self.doc,bad],"base")
            self.assertEqual(before,self.ed)
        with self.assertRaises(ValueError):
            apply_editorial_corrections(self.ed,self.bind,[self.doc,self.doc],"base")
        self.assertEqual(self.ed["edition"]["directGreek"]["sections"]["1"][0]["text"],"old")
    def test_empty(self):
        self.assertEqual(apply_editorial_corrections(self.ed,self.bind,[],"base"),0)

if __name__ == "__main__":
    unittest.main()
