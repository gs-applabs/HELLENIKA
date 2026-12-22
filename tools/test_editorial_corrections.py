"""Synthetic tests for the editorial overlay; no corpus or Windows required."""
import copy
import unittest
from apply_translation_deltas import apply_editorial_corrections, apply_base_corrections, apply_work_title_corrections
import hashlib

class EditorialOverlayTest(unittest.TestCase):
    def setUp(self):
        self.ed = {"edition": {"directGreek": {"sections": {"1": [{"text": "old", "requires_philological_review": True}], "2": [{"text": "old2", "requires_philological_review": True}]}}}}
        self.bind = {("work","1"): ("edition","label","hash",123,"blob"), ("work","2"): ("edition","label2","hash2",124,"blob2")}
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
                            ("label","bad"),("delta_pass",125),("ref","3"),("revised_el"," "),("revised_el","old2")]:
            with self.subTest(field=field,value=value):
                bad = copy.deepcopy(self.doc)
                bad["entries"][0] = dict(work_id="work", ref="2", label="label2", source_grc_sha256="hash2", delta_pass=124,
                                         delta_git_blob="blob2", original_el="old2", revised_el="new2")
                bad["entries"][0][field] = value
                before = copy.deepcopy(self.ed)
                with self.assertRaises(ValueError):
                    apply_editorial_corrections(self.ed,self.bind,[self.doc,bad],"base")
                self.assertEqual(before,self.ed)
        with self.assertRaises(ValueError):
            apply_editorial_corrections(self.ed,self.bind,[self.doc,self.doc],"base")
        self.assertEqual(self.ed["edition"]["directGreek"]["sections"]["1"][0]["text"],"old")
    def test_wrong_base_or_status(self):
        for field,value in [("base_corpus_sha256","wrong"),("status","CERTIFIED"),("format","wrong")]:
            with self.subTest(field=field):
                bad = copy.deepcopy(self.doc); bad[field] = value
                before = copy.deepcopy(self.ed)
                with self.assertRaises(ValueError):
                    apply_editorial_corrections(self.ed,self.bind,[bad],"base")
                self.assertEqual(before,self.ed)
    def test_empty(self):
        self.assertEqual(apply_editorial_corrections(self.ed,self.bind,[],"base"),0)

class BaseEditorialOverlayTest(unittest.TestCase):
    def setUp(self):
        self.base = {"editions/b.json": {"sections": [{"ref": "1", "label": "L", "grc": "πηγή", "en": "old English"}],
                     "directGreek": {"sections": {"1": [{"start":1,"end":2,"text":"old Greek"}]}}}}
        self.ed = copy.deepcopy(self.base)
        self.works = {"w":{"bundle":"b"}}
        self.entry = dict(work_id="w",ref="1",label="L",source_grc_sha256=hashlib.sha256("πηγή".encode()).hexdigest(),
                          greek={"original_blocks":[{"start":1,"end":2,"text":"old Greek"}],"revised_blocks":[{"start":1,"end":2,"text":"new Greek"}]},
                          english={"origin":"section","original":"old English","revised":"new English"})
        self.doc = dict(format="HELLENIKA base editorial correction v1",status="AI_REVIEWED_DRAFT",base_corpus_sha256="hash",entries=[self.entry])
    def test_existing_translation_revised_without_source_mutation(self):
        self.assertEqual(apply_base_corrections(self.ed,self.base,self.works,self.doc,"hash"),2)
        e=self.ed["editions/b.json"]
        self.assertEqual(e["sections"],self.base["editions/b.json"]["sections"])
        self.assertEqual(e["directGreek"]["sections"]["1"][0]["text"],"new Greek")
        self.assertTrue(e["directGreek"]["sections"]["1"][0]["requires_philological_review"])
        self.assertEqual(e["views"]["en"][0]["en"],"new English")
    def test_historical_base_recovery_keeps_credit_and_validates_before_mutation(self):
        self.entry["source_provenance"] = {"kind": "historical_translation", "translator": "Jebb",
            "credit": "Jebb / Perseus Digital Library", "source_url": "https://example.org/source",
            "source_blob": "a" * 40, "source_card": "1", "license": "CC BY-SA 4.0",
            "license_url": "https://creativecommons.org/licenses/by-sa/4.0/", "alignment": "exact card"}
        self.entry["editorial_note"] = "Source recovery"
        invalid = copy.deepcopy(self.doc)
        del invalid["entries"][0]["source_provenance"]["license"]
        with self.assertRaises(ValueError):
            apply_base_corrections(self.ed,self.base,self.works,invalid,"hash")
        self.assertEqual(self.ed,self.base)
        self.assertEqual(apply_base_corrections(self.ed,self.base,self.works,self.doc,"hash"),2)
        row = self.ed["editions/b.json"]["views"]["en"][0]
        self.assertEqual(row["en"],"new English")
        self.assertEqual(row["status"],"HISTORICAL_TRANSLATION_REVIEW_PENDING")
        self.assertEqual(row["source_provenance"],self.entry["source_provenance"])
        self.assertIn("Jebb / Perseus Digital Library",row["source"])
        self.assertEqual(row["editorial_note"],"Source recovery")
        self.assertTrue(row["requires_philological_review"])
    def test_stale_english_does_not_apply_greek(self):
        self.entry["english"]["original"]="stale"
        before=copy.deepcopy(self.ed)
        with self.assertRaises(ValueError):
            apply_base_corrections(self.ed,self.base,self.works,self.doc,"hash")
        self.assertEqual(before,self.ed)
    def test_duplicate_and_wrong_source_rejected(self):
        for duplicate in (True,False):
            doc=copy.deepcopy(self.doc)
            if duplicate: doc["entries"].append(copy.deepcopy(doc["entries"][0]))
            else: doc["entries"][0]["source_grc_sha256"]="wrong"
            with self.assertRaises(ValueError):
                apply_base_corrections(self.ed,self.base,self.works,doc,"hash")
            self.assertEqual(self.ed,self.base)

class WorkTitleCorrectionTest(unittest.TestCase):
    def setUp(self):
        self.works = {"w":{"title":"Wrong","bundle":"e","en":"Wrong English","translationCoverage":{"el":{"total":1}}}}
        self.bindings = {("w","1"):("editions/e.json","p","hash",1002,"blob")}
        self.entry = dict(work_id="w",bundle="e",original_title="Wrong",revised_title="Right",
                          revised_english_title="Right English",source_refs=[dict(ref="1",label="p",source_grc_sha256="hash")],
                          source_references=["https://example.org/edition"])
    def test_title_only(self):
        self.assertEqual(apply_work_title_corrections(self.works,self.bindings,[self.entry]),1)
        self.assertEqual(self.works["w"]["title"],"Right")
        self.assertEqual(self.works["w"]["en"],"Right English")
        self.assertEqual(self.works["w"]["translationCoverage"],{"el":{"total":1}})
    def test_reject_stale_duplicate_and_incomplete_atomically(self):
        for changed in [dict(original_title="Stale"),dict(bundle="other"),dict(source_refs=[]),
                        dict(source_refs=[dict(ref="1",label="p",source_grc_sha256="bad")]),
                        dict(source_references=[])]:
            before = copy.deepcopy(self.works)
            with self.assertRaises(ValueError):
                apply_work_title_corrections(self.works,self.bindings,[dict(self.entry,**changed)])
            self.assertEqual(self.works,before)
        with self.assertRaises(ValueError):
            apply_work_title_corrections(self.works,self.bindings,[self.entry,self.entry])
        self.assertEqual(self.works["w"]["title"],"Wrong")

if __name__ == "__main__":
    unittest.main()
