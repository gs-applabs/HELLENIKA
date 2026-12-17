# HELLENIKA 1.5 intro recovery

- Checked all 12 available branches including main, preview and installer QA, and the v1.1.2-beta source tree: no standalone MP4/WebM intro master located. Two older release tag tree requests returned 404.
- The common owner package Spectrum-V2-Footer-R5-all-apps.zip is mentioned by PGK's guide but not found in available Library or organization search. No other application's video may be substituted.
- Latest accessible beta setup listed: HELLENIKA-1.1.2-BETA-Setup.exe (281361437 bytes), with SHA-256 sidecar. Isolated recovery workflow checks the hash and lists installer entries without executing the installer or publishing files. Embedded resources still require independent review.
- New preview vector available: Hellenika.Desktop.Wpf/Resources/App15-preview.svg, Git blob ca2b7e26b2beb33843add7d0df3abb7aeb8dbae2. The intro setting remains disabled until genuine approved master is recovered and rendered. PGK opening lineup also includes HELLENIKA; that icon replacement remains pending frame verification.
- No production edits or claims of recovery/render success.


## V2 technical admission — source-only follow-up

The existing importer now inspects the exact independently hash-approved bytes with local ffprobe before creating any project files. Expected recorded V2 profile: 1920x1080 H.264/AAC, one video/audio stream, nominal and average 30 fps, 450 decoded frames, 15-second container duration (one-frame tolerance). No transcoding or approval generation; the original is never overwritten. ffprobe must be installed locally (or supplied via --ffprobe); missing tool, timeout or mismatch blocks import. A profile mismatch requires independent provenance reconciliation, never silent conversion. Frame-rate metadata and count do not establish every frame timestamp, brand identity, visual correctness or Windows codec playback. Claude owns real-master inspection, timing verification and native QA.

Original V2 and original ZIP still unavailable; no import, render, build, test, certification or production promotion performed. The source change is isolated to the existing 1.5 preview branch and preserves main's parallel editorial work.
