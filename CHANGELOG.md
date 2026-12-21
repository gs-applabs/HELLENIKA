# Ιστορικό

## Μη δημοσιευμένες αλλαγές
- Κατεστραμμένο αρχείο σημειώσεων διατηρείται στην άκρη και γίνεται επαναφορά από αντίγραφο ασφαλείας (`.bak`)· αρχείο που δεν διαβάζεται δεν αντικαθίσταται.
- Οι σημειώσεις και η θέση ανάγνωσης αποθηκεύονται αυτόματα· η αποτυχία αποθήκευσης εμφανίζεται και ζητείται επιβεβαίωση πριν το κλείσιμο.
- Επιτρέπεται ένα μόνο ανοιχτό παράθυρο της εφαρμογής.
- Νέα διάταξη αναγνωστηρίου: χαμηλότερη επικεφαλίδα και εργαλειοθήκη, μενού «Εργαλεία» και «Γραφή», σημειώσεις και εξώφυλλα σε πλαϊνή στήλη.
- Πηγή και άδεια κάθε κειμένου στην πλαϊνή στήλη και σε όλες τις εξαγωγές και την εκτύπωση.
- Οι μεταφράσεις χωρίς φιλολογικό έλεγχο σημαίνονται ως πρόχειρες στον αναγνώστη και στις εξαγωγές.
- Η σελιδοποίηση Α5 γίνεται χωρίς πάγωμα, με λιγότερες μετρήσεις ανά σελίδα, πρόοδο και ακύρωση.
- Αναδιάταξη βιβλιοθήκης: συμπαγής πλοήγηση, μία σειρά γραμμάτων, μικρότερα εξώφυλλα, αρίθμηση σελίδων στην κορυφή. Το Enter ανοίγει έργο ή συγγραφέα και αναζητεί μέσα στο έργο.
- Εμφάνιση κατά το Opsis.UI 0.6.0: ενιαία χειριστήρια σε όλα τα θέματα, δακτύλιος εστίασης, λεπτές μπάρες κύλισης, σήμανση της ενεργής γλώσσας.
- Επτά θέματα από μενού (Σκοτεινό, Φωτεινό, Περγαμηνή, Μεσάνυχτα, Δάσος, Αυγή, Υψηλή αντίθεση) με ελεγμένη αντίθεση κειμένου και γραμμή τίτλου στο χρώμα του θέματος.
- Δοκιμές `tests/Hellenika.Tests` και έλεγχος ύψους κειμένου στο `--smoke-ui`.
- Η αναζήτηση δέχεται πολλές λέξεις από τίτλο, συγγραφέα και είδος μαζί. Διορθώθηκε η ταξινόμηση και το φίλτρο γράμματος σε πολυτονικά γράμματα, αγκύλες και αποστρόφους· οι λατινικοί τίτλοι ακολουθούν τους ελληνικούς.
- Η εύρεση μέσα στο έργο προχωρά από εύρημα σε εύρημα και το επισημαίνει.
- Εξώφυλλο και στα συνδεδεμένα έργα και στην αλλαγή καρτέλας.
- Μήνυμα και τοπικό αρχείο `errors.log` σε αποτυχία εκκίνησης ή απρόβλεπτο σφάλμα.
- Στις εγκατεστημένες εκδόσεις ελέγχεται η ακεραιότητα του αρχείου της βιβλιοθήκης και του τόμου χειρογράφων.
- EPUB με σωστή γλώσσα κειμένου, Word με επικεφαλίδες, σωστή κεφαλίδα εκτύπωσης HTML με αποστρόφους.
- Ο περιτυλιγμένος installer κρατά κλειδωμένα τα αρχεία του όσο εκτελείται η εγκατάσταση.
- CI: ενέργειες καρφωμένες σε commit, καρφωμένη έκδοση Inno Setup, ελάχιστα δικαιώματα. Η δημοσίευση έκδοσης γίνεται μόνο με ρητή επιλογή «publish».
- `THIRD_PARTY_NOTICES.md` και άδειες μέσα στην εγκατάσταση.

## 1.1.0-beta — 2026-11-26
- Ένδειξη BETA, αυτοτελής στόχος Windows x64, Inno Setup.
- Έλεγχοι πλήρους corpus, reader state, θέματα, εξαγωγές και εγκατάσταση/απεγκατάσταση.
- Ατομική αποθήκευση προφίλ και αποδέσμευση παλαιών εικόνων.
- Η δημοσίευση εκκρεμεί έως την επιτυχή εκτέλεση με πραγματικό corpus.

## 1.0.5-beta — 2026-11-25
- Ανεξάρτητο αποθετήριο HELLenika, ένδειξη BETA στον τίτλο και στα μεταδεδομένα.
- Μεταφορά του WPF κώδικα από Opsis.UI b9b36fd, με WebP, αναγνωστήριο, εξαγωγή και δοκιμές.
- Διαθέσιμο ξεχωριστό ελεγμένο offline πακέτο με 4.067 έργα, MASTER και αναφορές.
- Εκκρεμεί η μεταφορά του μεγάλου πακέτου σε release asset, η ανεξάρτητη Windows δοκιμή με παραγωγικό corpus, η χωριστή επαλήθευση χειρογράφων και η ενημέρωση ιστότοπου.

## P1136 — Corpus production
- qwm-ap 34–41: 8 new draft entries; 2682 Greek words, 2572 provisional qualifying words. No reader promotion.
<!-- R5-CONTINUITY {"id":"R5-HEL-P1136","baseline":"1554cbf2b55b937da35b00ef08df586895686d8f","requirements":["HEL-02","R45-LIT-02","HELLENIKA-CORPUS"],"existing":["P1135 c4e226b8a92c2fedc80d473a2bc126307a53301b","data/library-audit/P1112/b8ca44e76372/aristides-qwm-ap-source.json@bb6cd672b7d30bc8e3a7b83fe06ebda96e07a536","P1135 six successful push workflows"],"delta":"New direct draft EL refs 34–41; index/checkpoint and UGT-34; record P1135 CI evidence.","paths":["data/translation-deltas/P1136.json","data/translation-deltas/index.json","data/translation-checkpoint.json","data/translation-reviews/UGT-10001-33.json","data/translation-reviews/UGT-10001-34.json","data/source-bibliography/UGT-10001-34-A.json","CHANGELOG.md"],"preserve":["stable work/ref IDs and pinned source metadata","existing base binary and reader branch","prior translation entries and unreviewed status"],"design":"Nonvisual corpus-only change; no reader or artwork changes.","tests":["live main baseline checked","8 missing refs checked against pinned export and entire current index","Unicode word recount","P1136 CI pending"],"limitations":["raw source hash recomputation and independent philological collation pending","76 overlap groups unresolved","local E: not accessible","no release or runtime promotion"]} -->

## P1137 — Corpus production
- qwm-ap 42–49: 8 new draft entries; 2584 Greek words, 2413 provisional qualifying words. No reader promotion.
- P1136 continuity run failed due to incorrect field types. Original record retained; append correction below.
<!-- R5-CONTINUITY {"id":"R5-HEL-P1136-SCHEMA-CORR","baseline":"d918fb14fe65061615dcd747a95ca36f142159a1","requirements":["HEL-02","HELLENIKA-CORPUS"],"existing":"P1136 original evidence R5-HEL-P1136 at d918fb14; run 50836468255 failure: missing existing (expected nonempty string, got array).","delta":"Append correctly typed evidence without editing the prior record; original failed run remains failed.","paths":["CHANGELOG.md"],"preserve":["Original P1136 record and text","No modification to validation workflow"],"design":"Nonvisual evidence correction.","tests":"Compared validator source in failed job log; existing, delta, design, tests, limitations are nonempty strings; requirements, paths, preserve are nonempty string arrays.","limitations":"This is corrective evidence, not a retroactive PASS or independent philological certification."} -->
<!-- R5-CONTINUITY {"id":"R5-HEL-P1137","baseline":"d918fb14fe65061615dcd747a95ca36f142159a1","requirements":["HEL-02","R45-LIT-02","HELLENIKA-CORPUS"],"existing":"P1136 d918fb14fe65061615dcd747a95ca36f142159a1; pinned data/library-audit/P1112/b8ca44e76372/aristides-qwm-ap-source.json@bb6cd672b7d30bc8e3a7b83fe06ebda96e07a536; run 50836468255 failed because existing/tests/limitations were arrays, not strings. Prior record preserved append-only.","delta":"Direct drafts refs 42–49; update current index, checkpoint, UGT-34; append schema-correct evidence superseding P1136 format only, no CI success retroactively asserted.","paths":["data/translation-deltas/P1137.json","data/translation-deltas/index.json","data/translation-checkpoint.json","data/translation-reviews/UGT-10001-34.json","data/source-bibliography/UGT-10001-34-B.json","CHANGELOG.md"],"preserve":["stable work/ref IDs and source metadata","existing base binary and reader branch","prior translation entries and append-only evidence"],"design":"Nonvisual corpus-only work.","tests":"Live main and missing refs checked against entire index and pinned source; word recount. New CI pending.","limitations":"P1136 historical continuity failure retained; no workflow bypass. Independent collation, raw hash recomputation, 76 overlap groups, local E: access and new CI pending; no release promotion."} -->

<!-- R5-CONTINUITY {"id":"R5-GOV-CONTINUITY-V2-MAIN","baseline":"3cfca2626513ddaddda02bfab5c126b7f7f81875","requirements":["R45-GOV-01","R45-GOV-04"],"existing":"V1 reusable check 9ea53a9ea823db4dfe0fdef574ff30402bc99c8e; validated V2 c29935ac59491fa303cf9ad36843440a22bdcaed, central run 50835892359 (30 regression cases, both jobs PASS).","delta":"Change only the existing reusable workflow pin to V2; record this exact governance delta in the existing journal.","paths":[".github/workflows/r5-continuity.yml"],"preserve":["Existing application source and branch history","All prior approved requirements, assets and local journals","Native CI, editorial, design and release gates"],"design":"Nonvisual governance-only change; no application or artwork modifications.","tests":"Central V2 30/30 PASS; exact repository invocation pending.","limitations":"Structural validation only; no branch protection or application certification."} -->

## P1138 — Corpus production
- qwm-ap 50–59: 10 new draft entries; 3356 Greek words, 3339 provisional qualifying words. No reader promotion.
<!-- R5-CONTINUITY {"id":"R5-HEL-P1138","baseline":"a71d1ec092bee3a553044e1156a0314163964007","requirements":["HEL-02","R45-LIT-02","HELLENIKA-CORPUS"],"existing":"P1137 3cfca2626513ddaddda02bfab5c126b7f7f81875; pinned data/library-audit/P1112/b8ca44e76372/aristides-qwm-ap-source.json@bb6cd672b7d30bc8e3a7b83fe06ebda96e07a536; P1137 continuity run 50837946047 success; V2 governance pin a71d1ec.","delta":"Direct drafts refs 50–59; update index, checkpoint, UGT-34 and bibliography.","paths":["data/translation-deltas/P1138.json","data/translation-deltas/index.json","data/translation-checkpoint.json","data/translation-reviews/UGT-10001-34.json","data/source-bibliography/UGT-10001-34-C.json","CHANGELOG.md"],"preserve":["stable work/ref IDs and source metadata","existing base binary and reader branch","prior translation entries and append-only evidence","V2 continuity workflow"],"design":"Nonvisual corpus-only work.","tests":"Live main and missing refs checked against entire index and pinned source; Unicode word recount; P1137 continuity success confirmed. P1138 CI pending.","limitations":"Independent collation, raw hash recomputation, 76 overlap groups, local E: access and new CI pending; no release promotion."} -->

## P1139 — Corpus production
- qwm-ap 60–81: 22 new draft entries; 6524 Greek words, 6500 provisional qualifying words. Consolidated batch, no reader promotion.
<!-- R5-CONTINUITY {"id":"R5-HEL-P1139","baseline":"6eab3adb256c13367bd9bc532cf10d5860e5d722","requirements":["HEL-02","R45-LIT-02","HELLENIKA-CORPUS"],"existing":"P1138 6eab3adb256c13367bd9bc532cf10d5860e5d722; pinned data/library-audit/P1112/b8ca44e76372/aristides-qwm-ap-source.json@bb6cd672b7d30bc8e3a7b83fe06ebda96e07a536; P1138 continuity run 50841875724 success.","delta":"Consolidated direct drafts refs 60–81 in one pass; update index, checkpoint, UGT-34 and bibliography.","paths":["data/translation-deltas/P1139.json","data/translation-deltas/index.json","data/translation-checkpoint.json","data/translation-reviews/UGT-10001-34.json","data/source-bibliography/UGT-10001-34-D.json","CHANGELOG.md"],"preserve":["stable work/ref IDs and source metadata","existing base binary and reader branch","prior translation entries and append-only evidence","V2 continuity workflow"],"design":"Nonvisual corpus-only work.","tests":"Live main and missing refs checked against entire index and pinned source; Unicode word recount; P1138 continuity success confirmed. P1139 CI pending.","limitations":"Independent collation, raw hash recomputation, 76 overlap groups, local E: access and new CI pending; no release promotion. Larger batch is not an independently measured throughput benchmark."} -->
