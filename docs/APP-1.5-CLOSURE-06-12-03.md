# R4.1 closure 06–12, pass 03 — alpha.12

- Full-corpus ranked top 300 verified results; bounded priority queue, total match count, deterministic ties. Whole-word, metadata and heading signals; no early stop at 300.
- Preserve Greek CompareInfo semantics (no unsafe normalization-based exclusions); stable section reference. A persistent inverted index for this collation remains open.
- Added regression assertions for ranking. CI/native benchmarks and visual acceptance pending. No corpus, shared UI or agent changes.
