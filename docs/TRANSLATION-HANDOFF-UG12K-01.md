# HELLENIKA — cumulative translation production: Teles 01E and Herodotus 303A–D

Date: 2026-12-17. Session target: 12,000 newly translated words across EL and EN, counted by whitespace from exact committed translation fields; excludes source Greek, notes and reuse.

| Package | Commit (final source state) | Unique refs | EL words | EN words |
|---|---|---:|---:|---:|
| TELES-01E | bec602ac3b3313c9dc641e6d2bc6670a1071f82c | 2 | 1904 | 1997 |
| HER-303A | 085dd23a50175d719a4f62a40c422857fc976d52 | 51 | 2394 | 0 |
| HER-303B | 051f6b0ec2bec9eccecd57d9bd7e110dd804f3d3 | 58 | 2816 | 0 |
| HER-303C | a327560065d1327c7c34e408e0225afb21a73ce7 | 52 | 2668 | 0 |
| HER-303D | ce35b1bc1da81c74c65aa007eae5dbb1b12fb21f | 14 | 669 | 0 |
| Total | | 177 | 10451 | 1997 |

Total 12448 words, 177 distinct source refs, 179 language-specific renderings. All five packages read back at pinned commits. No overlap against the inspected active delta index; no production admission or changes to counters. 

Teles kkk: cumulative A–E candidate coverage 17/17 EL and 17/17 EN across 8 catalogue records. Existing EL 9 refs, 8 new EL; 15 new EN and 2 exact reuse mappings. See docs/TELES-EDITORIAL-HANDOFF-01-EL.md for A–D and supplement it with 01E. This supersedes its remaining two untranslated refs. All Teles candidate entries require independent review and safe admission, not certification or automatic 20-pass closure.

Herodotus elu-aa: 175 new Modern Greek candidate refs 3.8.1–3.53.7, following indexed P392 through 3.7.2. Next new reference 3.54.1. Source: Herodotus, Histories, A.D. Godley Greek TEI, Perseus Digital Library (Tufts University), https://www.perseus.tufts.edu/ ; https://github.com/PerseusDL/canonical-greekLit/blob/master/data/tlg0016/tlg001/tlg0016.tlg001.perseus-grc2.xml ; exact blob 1e99b8f1e81d6477b4231c969201c388a46a4c80, CC BY-SA 4.0. Candidate licensing and attribution included. Four TEI editorial marks recorded: deletion 3.14.11 and 3.51.2, gap 3.39.2 and 3.49.1. A and C follow-up commits preserve these; do not silently reconstruct missing words. Recheck source mapping and canonical runtime hashes using existing tools before any delta admission. No independent review, CI verification or production release in this session. Greek translation coverage counters remain unchanged; report candidate counts separately. Corrections to the Perseus text itself are not proposed.

Exact file evidence:
- data/translation-drafts/TELES-01E-kkk-ae-bilingual.json — blob 531908b85ddf4dc64a79905a70223d739a92a0c2; refs 1–2
- data/herodotus-editorial-reviews/HER-303A-thalia-sections-008-020-el.json — blob ed5255d4395f88b1094916aced346f1e76ef3a14; refs 3.8.1–3.20.2
- data/herodotus-editorial-reviews/HER-303B-thalia-sections-021-035-el.json — blob b194feda53452e600a6bf45babd957df8983a0d5; refs 3.21.1–3.35.5
- data/herodotus-editorial-reviews/HER-303C-thalia-sections-036-051-el.json — blob 61c9037eeb8011503f90abeb19fb1ffeb509a77c; refs 3.36.1–3.51.3
- data/herodotus-editorial-reviews/HER-303D-thalia-sections-052-053-el.json — blob 0a78bc1d3706a8da7c912c2ebc1973be0853fa29; refs 3.52.1–3.53.7
