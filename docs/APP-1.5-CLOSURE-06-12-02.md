# R4.1 closure 06–12, pass 02 — alpha.11

- Local disposable per-work text index, SHA-256 payload check, versioned keys, atomic writes, fallback to source; up to 128 MiB / 2048 entries (16 MiB per entry). No notes, queries or corpus edits.
- Exact archive fingerprint + compiled module identity; cache original text, retain CompareInfo semantics. Results resolve by stable section reference; recent opened work preferred at startup.
- Added regression assertions for disk round-trip, revision separation and corruption rejection. Windows CI pending; no performance measurements, persistent inverted index or real-corpus acceptance claimed.
