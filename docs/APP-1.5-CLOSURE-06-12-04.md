# R4.1 closure 06–12, pass 04 — alpha.13

- Optional exact-token polytonic mode with persistent collation-sort-key postings; sort version key, bounded fallback and exact CompareInfo verification. Existing full phrase/substring mode retains its culture-aware scan. Snapshot import validates and deserializes the same bounded byte buffer, rejects duplicate JSON keys. Fixture assertions added.
- Native CI/visual acceptance and full-corpus measurements pending. No corpus, shared UI or agent changes.
