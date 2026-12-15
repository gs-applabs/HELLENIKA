# Application 1.5 — ChatGPT-only UI/UX

Baseline: f46abb06a1348911f40bb237f9d4ce0eeca4ecbe; branch chatgpt/app-1.5-uiux; target 1.5.0, current development 1.5.0-alpha.1. No release authorization.

Only ChatGPT changes app UI/UX here. Claude and other agents retain their existing main/editorial/corpus branches. Do not merge this branch into main or publish installers automatically. No edits to corpus, translations, artwork contracts, editorial data, release feeds or canonical Opsis.UI pins in this pass. Reconcile upstream changes via reviewed forward merges from main; for PGK, the active corpus migration is not assumed merged. Avoid shared installed profile during testing; separate test environment until profile and installer isolation are implemented.

Pass 01: branch isolation, prerelease assembly identity, 16 vector icon replacements in MainWindow. Preserved click handlers, commands and dynamic theme foreground. No Windows build or runtime acceptance yet. Existing app icons, installer versions, help/version strings and remaining controls are deferred. See central R4.1 addendum.
