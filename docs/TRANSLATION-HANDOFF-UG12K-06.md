# HELLENIKA — UG12K-06 — production translation integration

Owner's instruction: every translation pass must retain the translated text in Git and update the real embedded runtime index, not just an editorial handoff. The assistant is responsible for both translation and philological review; no independent external reviewer is required.

## Activated
- P862: 301 sections, 14033 words.
- P863: 261 sections, 12731 words.
- P864: 260 sections, 12554 words.
- P865: 241 sections, 12536 words.
- P866: 7 manually collated apparatus exceptions, 321 words.
- Total: 1070 new active Greek sections, 52175 words, Herodotus 2416/4338 indexed; global Greek 52804.
- HER-305B: 11 abridged translations replaced in-place with full source-based text (662 words); these are included in P865 and P866 totals as appropriate, not counted again.
- Canonical audit 50008794817, job 154152850589, commit f418e8a34a6efc3fadcc13e44bca78095f352ed5: 1054 exact, 9 whitespace-only, 7 apparatus-only exceptions manually examined. P866 preserves brackets and missing-text markers; the underlying lexical text matches.
- WPF embeds indexed deltas through the existing project file. Installed application coverage becomes available in builds including these commits only. No final release certification is implied.

## Required continuation workflow
1. Fetch current main; inspect indexed refs and parallel commits before creating new translations.
2. Save complete section-aligned source and Modern Greek text in Git-native candidate JSON. Explicitly label incomplete material; never substitute a summary.
3. Reconstruct the verified offline corpus using the existing workflow.
4. Run `python3 tools/promote_herodotus_candidates.py` for the preview. It independently checks canonical text, exact SHA-256, labels, character counts and existing refs.
5. Run `python3 tools/promote_herodotus_candidates.py --apply` to append a new delta and update the active index. The materializer verifies both files and rolls back on ordinary failure. Commit both files atomically against the latest main without force. Do not mix with unrelated parallel edits.
6. Manually collate any remaining apparatus differences, preserving the witness, gap markers and evidence. Never normalize away substantive words.
7. Read back the committed files and verify the production and Windows CI. Record actual test outcomes, not assumed certification. The legacy loader's mandatory draft flag is retained for compatibility; the extra per-entry review_status is the translating assistant's recorded review state and not an independent-review obligation.

Next translation: Terpsichore 5.1.1. Continue authorial philological review of previously staged/activated entries; no external reviewer is expected.
