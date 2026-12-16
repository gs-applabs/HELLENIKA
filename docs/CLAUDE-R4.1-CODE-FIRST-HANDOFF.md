# HELLENIKA — cumulative R4.1 code-first handoff (01–06)

Scope: isolated preview branch `chatgpt/app-1.5-uiux`, source changes only. Production main importer is separately maintained. No release authorization. No new builds, native runs, tests or certification by ChatGPT for these passes. Refresh exact heads before acting; preserve parallel changes and the existing 0.6.1 ABI/hash gate. The approved OPSIS.UI 0.7.0 producer and consumer admission remain separate.

## Source ledger

| Pass | Exact commit | Scope |
|---|---|---|
| 01 | 3835be933c6b0860efa7d12be0db53605029b6ba | Main importer staging and no-overwrite publication |
| 01 | a7b68a7ddd00b1a8d043396d377f08ae82508191 | Main importer writable handle flush |
| 01 | ca2aa7ad3c31f021c05c64d09e89bf3e7d645f4f | Cache path checks/cancellation |
| 01 | 410b233e9aa2c085dd0444871907b23aa468f072 | Profile JSON shape |
| 01 | ad133d7cd27f01b18ca6b847d1df59ef1f82966f | Stable reader references |
| 01 | 66d0f762608d13c218e49bc03e04ac21ea9bd3ed | Stable navigation UI |
| 01 | 0001bae72e181caa1bd0764eaea462c663c35c02 | Unique section cache |
| 02 | fee56b1aedb598cf7a3b970d478acc2769759eb2 | Personal record identity |
| 02 | 8efeef2eefaec63b93d02f7c228b4818eea03b8a | Annotation access warning |
| 02 | a725d9bd98c52210fbfcbe53b74c524318beedd2 | Export mode admission |
| 02 | fa01000ed64be42a50e8e1ec875cbdeb9a9971e6 | A5 mode admission |
| 02 | e97e5548046795102cd7573f5ccd3abf592b5f84 | Exact importer reconciliation |
| 02 | 579ec1a5d84a0a47bc8f55d33bbda7d5555341b5 | Common reference resolver |
| 02 | 310afeb8c19514441e0911ad6fe1489c1dbf3b47 | Corpus/concordance navigation |
| 02 | 9bbaae529f792e05e631ce3e1f927893e2c50d49 | Ambiguous highlight preservation |
| 03 | b4d18a2023e375a20f015ad2859612ff5878be24 | Installer mutex |
| 03 | 8dac1ec9286506c207cf26d20c4986ca588d4324 | Startup preferences and splash |
| 03 | 57bfc0ebd4d5f1d16e5bd49395cb13b3590a9874 | System contrast theme |
| 03 | 3f2119088fc0407a347556b522c3f839ebd37c63 | Live contrast and appended corpus check |
| 03 | 89bdcc5ec7a86572cc792763ebdcf1d12a734ed3 | Updater PE admission and staging |
| 03 | ec297ed3300b7aa142044604af42c6ac80561409 | Local intro player |
| 03 | a244c845e89fa14ebbae9bd70d757d0e5aeeab26 | Intro build hash admission |
| 03 | 695ff37e15e742f137b499d43a9f5dd17ef21e2e | Intro settings/replay |
| 03 | d0828f37390960f4864303c9bf55dd0eb5f4b141 | Startup/setup-only playback |
| 03 | 951c39386f742eac0f7d4067fa49f9ce71529158 | Optional installer playback |

Parent registry: https://github.com/gs-applabs/gs-applabs/blob/89aa2f6004f3c36b982661caf1a0b6017c585c18/docs/roadmap/R4.1/TASKS.json

## Intro asset admission (external dependency)

No authentic HELLENIKA video or approved digest was recovered or supplied. The implemented candidate is local MP4 playback using WPF MediaElement; native codec support and original source format are not verified. Do not copy the other application's video or generate a fake approval. If the authenticated master is another format, reconcile the player or create a reviewed derivative with source provenance and approval, never silently replace the master.

After approval, supply `Hellenika.Desktop.Wpf/Resources/hellenika-intro.mp4` and `Resources/IntroApproval.sha256` containing exactly one reviewed SHA-256. Build rejects an incomplete pair or mismatched digest. Publish copies video to `assets/intro/hellenika-intro.mp4`; the approval hash is embedded in the application. Runtime checks actual bytes. Missing pair leaves intro inactive. Native verify: exact hash, no-asset/mismatch, startup opt-in, replay, Esc, timeout, failure and high contrast/reduced motion; optional setup-only switch does not open corpus or write reader profile. Installer checkbox is unchecked and absent when video is not packaged. No production updater in preview.

## Remaining source and independent acceptance

- Full branch reconciliation and exact 0.7.0 WPF candidate producer, ABI and hash admission. Do not substitute DLL or change release identity.
- Full requirement-level audit of existing reader, specialist dialogs, export and installer. Do not count content gaps as code gaps. Historical reader readiness estimate 80%, no current measured code closure.
- On disposable Windows .NET 11: compile exact branch, run existing suites, investigate first real failure, validate shared UI, 960x620 triple pane, DPI, keyboard/screen reader, high contrast transition and reduced motion. Static inspection identified legacy smoke-reader checks for heart/star prefixes despite current text labels; verify underlying state assertions and reconcile stale UI assertions without weakening them.
- Use isolated fixture profiles and real corpus only for approved offline acceptance, including overlay and sidecar hash checks, stable reference ambiguity, duplicate/corrupt notes, import conflict/no-overwrite, cache fallback, A5 five modes, PDF/DOCX/HTML/EPUB/TXT. Verify installer mutex, uninstall/reinstall, no profile loss, updater bad hash/non-PE/cancel and stable-vs-preview isolation. Updater checks PE structure, not Authenticode. Reparse-point checks are defensive, not a race-proof boundary.
- Report source residuals separately from certification; no release without explicit approval. Editorial synopses, artwork, translations and actual video remain their own content lane. This handoff supplements, not replaces, the previous editorial cumulative package.

## PASS 04 — additional functional source implementation only

| Commit | Scope |
|---|---|
| 820f4e2bfc5c45db095aa01555266007d1761d09 | Personal passage index and stable opening |
| f8e716a56b13e675507ef1174c26e0c7e1a93980 | Cross-work browser and note/quote detail |
| 794952282482beeaf5d96908fb6af553f5db734f | Library navigation entry |
| e3a7b09ced2862215f9842a0a883d52057a3e585 | Standalone author detail, filters and existing source metadata |
| 168ade78131341c73731715bd480d74340b415bf | Author catalogue detail entry |
| 0a54b4e8ef033797b2acceb00918f9b01cde8a23 | Accessible binding |
| afa3f4422d3721736fef6b5167e558844c346cd3 | Work-to-author navigation |

Scope is implementation only per owner direction. Claude owns compilation, testing, final improvements and corrections, certification and evidence. No new test changes or execution, release, shared pin change, or corpus content edits in PASS 04. Personal index uses local profile records; author page reuses existing chronology and geographical metadata without increasing data coverage. Confirm actual WPF compilation and native behavior before assigning acceptance. Registry: https://github.com/gs-applabs/gs-applabs/commit/891d8e7c218706f3791549e347f16024b96310d1 . Cumulative 32 source commits across PASS 01–04. No new measured overall completion percentage.

## PASS 05 — scoped search and incremental cache implementation

| Commit | Scope |
|---|---|
| 66502519231d2d8c7c522d8dfc9946c748522c6e | Corpus search language, author and genre selection |
| e741c082d6243f82e2a337084b9d73ea32f63ba7 | Scoped corpus scan, ranking and progress |
| 9740c2fac8fd0a135b272ac2712958c5627d33eb | Deterministic per-work translation overlay fingerprint |
| 1bdc8a6e2a20d19b9d3ffc5a6fc7bcc6516e15ce | Per-edition search projection key |
| fc27fac760d12221287b86f21249d9ae2f3d983f | Incremental cache identity connected to search |

The current source inventory has 37 cumulative source commits in passes 01–05. Provisional implementation-coverage assessment from TASKS-CHATGPT.json: of 18 HELLENIKA software criteria (excluding PGK-only LIB14 and final QA/release LIB20), 16 have existing implementation evidence without an explicitly identified missing major functional module in this review. Their weight is 82/90 (91.11%). This is a source inventory estimate, not 16 verified closures or a measured code-completion score. LIB01 (weight 5) still requires exact approved OPSIS.UI 0.7.0 admission and branch reconciliation; LIB19 (weight 3) still requires authentic approved intro asset integration. LIB15 metadata coverage is separate; normal linguistic substring scan remains an exact functional fallback with optimization/relevance/latency review for Claude. All criteria retain their existing certification state. The unified registry still has no affirmative codeComplete measurement. Do not mark 100% source closure solely from this inventory.

Cache contract: per-edition decompressed byte digest plus validated overlay fields and explicit projection schema revision; no cache of user query or personal data. Bump projection version whenever searchable field extraction semantics change. Claude owns final corrections, improvements and validation of reuse, cache invalidation, corpus equivalence, accessibility, installation and certification. No builds/tests or release changes in this pass.
Registry: https://github.com/gs-applabs/gs-applabs/commit/adcbbb7b95d17ff22b6636315dbda92f6870d2e4

## PASS 06 — production source reconciliation and WPF candidate staging

| Commit | Scope |
|---|---|
| fe375fd603751e80b5e5b00ae37e4f8a7f8f8e97 | Reconcile historical English source credits and notes with incremental overlay fingerprint |
| 141b9be41f27fdc4cfe32b3f337818a497b46d77 | Reader credit/note propagation |
| cb2b65b29a3620b0cacda208b0da15d5398a1289 | Exact main apply_translation_deltas.py |
| f236983ca58e37651da87f7ac5e564998b502997 | Exact main english_overlay.py |
| 9b16bbd0c8771ffaed06d9c657bdd8fa548d960f | Exact WPF 0.7.0 producer package staging tool |

At source review, main a7b68a7 and preview c2bb649 diverged from f46abb0 (161 main / 115 preview commits before PASS 06). GitHub comparison returned 300 files; do not treat that list as exhaustive. Direct three-way directory listings identified the four source differences above, alongside importer already reconciled and two changed main test files intentionally left to Claude (tools/test_editorial_corrections.py, tools/test_english_overlay.py). Scope: application root, Services, Models, ViewModels, Views, Resources, tools and installer top-level files. No data migration, whole-tree merge, or changes to test files. All five source commits read back successfully.

Consumer staging: tools/stage_opsis_wpf070.py takes a producer reproducible WPF ZIP, a fresh destination, exact producer commit and independently known expected DLL SHA-256. It checks package members, manifest, ABI 0.6.1.0, product/file version 0.7.0, and hash, then emits candidate-only build arguments. It does not execute build, alter pins, or enable release publication. The historical delivery commit 55271412 contains WPF version/fileVersion 0.6.1/0.6.1.0 even though the unified package is named 0.7.0. No approved newer WPF package located in the published releases. Do not equate development producer source with an approved binary. Preserve existing pin until approved canonical delivery; Claude handles final integration checks, tests, corrections and certification.

Authentic intro still missing; existing local player/approval mechanism remains available for a reviewed original. No new source module is claimed for intro in this pass. Prior weighted inventory remains 82/90 (91.11% provisional coverage, not measured completion); both LIB01 and LIB19 remain open. 42 cumulative source commits across PASS 01–06. Registry: https://github.com/gs-applabs/gs-applabs/commit/fdd4ac735e70120dbfcfc5df92d9693f6cb3fd92 .
