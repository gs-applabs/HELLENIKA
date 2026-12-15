# R4.1 PASS 01–05 closure evidence (preview only)

- Pinned base: f46abb06a1348911f40bb237f9d4ce0eeca4ecbe
- Main inspected: 98a104dcd538aa917bed0d133fbe1b742740b289; 642 upstream changed paths relative to base, zero overlaps with preview paths at pre-closure audit. No merge or agent edits.
- Shared WPF DLL and manifest git blobs match base and main; pinned SHA-256 contract retained. Windows validation is not yet a pass.
- Preview branding: original SVG and 7-frame ICO; animated vector header. Legacy artwork retained; aesthetic acceptance pending.
- Motion: semantic command icons, dynamic menu and dialog icon helper, unload/deactivate reset, Windows high contrast and reduced motion plus persisted user preference. Remaining specialized dialog coverage subject to visual review.
- Theme: 10 themes, four independent paper modes, existing identities retained, preview profile isolation for settings. No edition/print typography change.
- Layout: compact/wide header and minimum reader height; Windows smoke checks added. CI synthetic fixture does not establish real-corpus or physical DPI acceptance.
- Existing visual contract invokes new check_app15_ui_contract.py. Native smoke adds App15Chrome. Final source/runtime/visual acceptance remain separate.
