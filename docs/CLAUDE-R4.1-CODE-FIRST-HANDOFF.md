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

## Unified UI 0.7.0 final closure — passes 01–04

This section supersedes the earlier WPF-only staging command in PASS 06. All previous source evidence remains historical. Four-pass closure covers the identified consolidation and consumer implementation scope, NOT verified complete product code or a production release.

| Pass | Repository | Exact commit | Source scope |
|---|---|---|---|
| Prior consolidation | Opsis.UI-public | 13794e6f8f59b2075c8afab05e842d0ee52748cf | FlatSlider |
| Prior consolidation | Opsis.UI-public | 2b0158fe81d52a7734b0d2f8642d408dc86ff801 | CompositionGlassRenderer |
| Prior consolidation | Opsis.UI-public | c6189bf0de616da4b82be09567dbf0e2c7dc47de | CompositionPaneBinding |
| 01 | Opsis.UI-public | cc2541987178a5d1613dd18264ea7d054cfdc0bc | 51 cinematic source files integrated into existing engine tree (32 new, 19 modified) |
| 02 | Opsis.UI-public | 89844d909a0f9712219bc20a27fd6fca93f62ee2 | Canonical unified manifest exposes WPF identity |
| 02 | HELLENIKA | 0fe1a9b1e56dbfd626a60119c59490fea9d5e7fc | Unified ZIP reader stages WPF alone |
| 03 | HELLENIKA | 786562ed703377d20a2ef7edf44ad4163634c8c2 | Common build/publish/preview installer deployment pin |
| 04 | Central registry | adab3c51b2d0e35385504166e23a5285294e03d2 | Source evidence, no certification credit |

Canonical producer source branch: candidate/ui-0.7.0. No second Cinematic Engine tree and no duplicate runtime versions. 51 production-oriented top-level Python modules transferred by exact Git blob identity from 432303d1. Existing test files untouched; changed/new upstream QA-only files and fixtures remain on their source branch for Claude to reconcile, as do non-source docs and workflow differences. Historical delivery branches remain untouched. Do not equate imported source with complete native functionality or full-tree convergence.

### Activation handoff

The unified consumer now accepts only the new unified 0.7.0 ZIP, with full member digests and exact design manifest. Invoke the existing tools/stage_opsis_wpf070.py with --package, --destination (fresh), --source, --sha256 (WPF DLL), and --package-sha256 (unified archive). Supply all three identities from independently approved producer evidence; do not derive trust from the package itself. The script emits candidate-only build arguments and does not change pins or publish.

One deployment pin in Hellenika.Desktop.Wpf/OpsisWpfPin.props retains the existing 0.6.1 product file version and exact hash until the approved 0.7.0 package exists. Frozen WPF ABI 0.6.1.0 is a separate identity. Only after explicit producer approval, update all source/delivery/version/hash fields together and use the exact DLL. Non-candidate publish emits opsis-wpf-pin.ini after comparing published DLL bytes; preview installer consumes the receipt, checks file version and SHA256. Use an Inno compiler supporting ISPP GetSHA256OfFile; verify compiler compatibility (the new gate may require a newer compiler than the prior minimum). The receipt is derived from the trusted build, not a standalone signature or independent approval. Candidate publish prohibition remains.

### Remaining work and status

- Claude: compile and correct exact producer and HELLENIKA source, reconcile remaining upstream QA/tests, verify generated design inventory and unified ZIP shape, run native/UI/installer/codec acceptance, obtain approved 0.7.0 producer package and update consumer pin; reconcile final branches and authorize release separately.
- Authentic intro asset remains absent; existing player and approved hash admission code remains inactive pending original asset.
- No new tests, builds, certification, publication or branch promotion performed. Product code is not established at 100%; previous weighted functional inventory remains provisional 82/90 (91.11%). 44 HELLENIKA source commits in total across prior 01–06 and this consolidation, plus five OPSIS.UI source commits (three prior component commits and two new producer commits). No tests or content changes credited as code.

## Original intro admission — V2 unchanged

- Source implementation: 1e42cfd7d2aaad5657be64f91e5cedc2be7a1b10 (`tools/import_approved_intro.py`). Existing build/player contract retained. Import exactly the original MP4, or its explicitly identified member from an independently hash-pinned ZIP. Supply reviewed video SHA-256 and approval reference; no generated approval, transcoding, overwrite, other-app substitution or playback certification.
- Prior project conversation records `GS-App-Labs-Intros-30fps.zip`, HELLENIKA V2, 1920×1080, 30 fps, 15 seconds, H.264/AAC MP4. Preserve V2 unchanged. Actual ZIP, exact member name and original SHA-256 not accessible in this session. Historical description is not the video itself.
- Existing installer recovery run 49515720332: SHA-256 passed; innoextract failed before a usable file list. No new run started. Do not infer the original is absent from installer.
- Full recursive production tree response truncated; five known upstream source differences already reconciled. No full convergence claim. Remaining external gates: original video, approved exact 0.7.0 WPF distribution and final branch reconciliation. No build/test/certification. Provisional HELLENIKA weighted functional inventory remains 82/90 (91.11%); 45 cumulative HELLENIKA source commits. Registry: 3954f3d5e64f75fd17b9d1b7ddbe90e15724708d.


## V2 technical admission — source-only follow-up

The existing importer now inspects the exact independently hash-approved bytes with local ffprobe before creating any project files. Expected recorded V2 profile: 1920x1080 H.264/AAC, one video/audio stream, nominal and average 30 fps, 450 decoded frames, 15-second container duration (one-frame tolerance). No transcoding or approval generation; the original is never overwritten. ffprobe must be installed locally (or supplied via --ffprobe); missing tool, timeout or mismatch blocks import. A profile mismatch requires independent provenance reconciliation, never silent conversion. Frame-rate metadata and count do not establish every frame timestamp, brand identity, visual correctness or Windows codec playback. Claude owns real-master inspection, timing verification and native QA.

Original V2 and original ZIP still unavailable; no import, render, build, test, certification or production promotion performed. The source change is isolated to the existing 1.5 preview branch and preserves main's parallel editorial work.


## R4.1 source follow-up — edition-bound search cache

The existing disposable corpus cache now uses a v2 namespace and SHA-256 over a fixed-length digest of the complete projection key plus the serialized payload. Copying an otherwise intact entry to another edition key no longer passes readback integrity. Old v1 entries are naturally missed and remain subject to the existing owned-index eviction policy; no corpus/profile migration. Recheck cache root and entry before eviction. These are corruption/reparse defenses, not authentication against a malicious local user or race-proof path isolation.

Three-way source inventory against common ancestor f46abb06a1348911f40bb237f9d4ce0eeca4ecbe: main 8ea9918c2348c4c066ad30df6aee466361c3f5cd, preview 9e8247864709d5b81814da56dec54aa31cbe01a4. 64/64/80 source files in WPF, tools and installer (selected source extensions). Main changes in LibraryRepository.cs and TranslationDeltaOverlay.cs already reconciled in preview; two divergent upstream test files left to Claude. No whole-tree merge, corpus/intro change or new QA. OPSIS.UI candidate 2f97efb8800a459d5b9b1dc0ac6d40a18eeff178 exists; public releases still 0.6.1, so approved binary pin unchanged. Source-only change; Claude owns compile, cache correctness/cross-key mutation and native verification. No completion or certification credit added.
