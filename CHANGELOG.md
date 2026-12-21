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

<!-- R5-CONTINUITY {"id":"R5-GOV-CONTINUITY-V2-DEV","baseline":"eadb6fae484d97a4749f898efa3e665bbf411cd4","requirements":["R45-GOV-01","R45-GOV-04"],"existing":"V1 reusable check 9ea53a9ea823db4dfe0fdef574ff30402bc99c8e; validated V2 c29935ac59491fa303cf9ad36843440a22bdcaed, central run 50835892359 (30 regression cases, both jobs PASS).","delta":"Change only the existing reusable workflow pin to V2; record this exact governance delta in the existing journal.","paths":[".github/workflows/r5-continuity.yml"],"preserve":["Existing application source and branch history","All prior approved requirements, assets and local journals","Native CI, editorial, design and release gates"],"design":"Nonvisual governance-only change; no application or artwork modifications.","tests":"Central V2 30/30 PASS; exact repository invocation pending.","limitations":"Structural validation only; no branch protection or application certification."} -->

## R5 — Responsive selection card and native evidence
- Η υπάρχουσα κάρτα έργου μεταφέρει τα πέντε χειριστήρια σε αναδιπλούμενη δεύτερη σειρά όταν στενεύει, με τα ίδια εικονίδια και εντολές.
- Ο απομονωμένος Windows fixture έλεγχος συλλέγει δύο PNG από το πραγματικό WPF layout, όχι από παραγωγικό corpus.
<!-- R5-CONTINUITY {"id":"R5-HEL-READER-RESPONSIVE-01","baseline":"413b2dec40f0016d3acfb8a174051f999eac9c21","requirements":["CORE-04","HELLENIKA-READER-LAYOUT","R41-LIB-05","HELLENIKA-ACCESSIBILITY","HELLENIKA-ACCEPT","R41-LIB-20"],"existing":"Reader candidate 413b2dec40f0016d3acfb8a174051f999eac9c21; R41-READER-MAIN-RECONCILIATION.md; existing MainWindow selection card with fixed third-column stack; existing responsive shell and native smoke; actual App15-preview.svg ca2b7e26b2beb33843add7d0df3abb7aeb8dbae2 and ICO 6e9ae62e25909e871f9d79b9e5f57210f46878c2 preserved.","delta":"Adapt existing selection card commands into a wrapped lower row below 620 DIP; retain wide right column and all five original commands. Add focused layout-state checks and native WPF render capture to isolated existing smoke CI.","paths":["Hellenika.Desktop.Wpf/MainWindow.xaml","Hellenika.Desktop.Wpf/MainWindow.SelectionCard15.cs","Hellenika.Desktop.Wpf/App.xaml.cs",".github/workflows/hellenika-wpf11-ci.yml","CHANGELOG.md"],"preserve":["Existing HELLENIKA 1.5 logo, animated glyphs, themes, actual reader commands and bindings","Corpus main a22b960ca51bba55a5177a0d9b0f86dfea2f0d16 and stable editorial IDs","Existing pinned WPF dependency, original profile isolation, all existing native smoke gates","No release or default promotion"],"design":"Actual XAML selection-card layout and current SVG/ICO read before change. Compact action row uses existing controls, resources and commands. New native fixture capture records candidate catalogue and compact triple reader; no before/after or physical DPI/production visual acceptance claimed.","tests":"Exact source anchors and branch head verified before commit. Added state checks for compact/wide and native fixture PNG collection. Windows build, existing tests and rendered output pending CI.","limitations":"No new approved art or video, no corpus transfer, no real-content or physical DPI test, no actual screenshots reviewed yet; 620 DIP breakpoint is an implementation choice subject to native review. All remaining R4.1/R5 gates retain prior status."} -->

## R5 — Startup presentation preferences
- Διατηρούνται οι παλαιές ρυθμίσεις, προστίθενται Ποτέ / Μία φορά / Πάντα, σίγαση και ένταση. Η προβολή «Μία φορά» καταγράφεται μόνο μετά από επιτυχή αυτόματη ολοκλήρωση.
- Το εγκεκριμένο αρχείο εισαγωγής εξακολουθεί να λείπει· δεν εισήχθη υποκατάστατο.
<!-- R5-CONTINUITY {"id":"R5-HEL-STARTUP-02","baseline":"f3202988338ed18db80c4fe7564aae6c9542bef7","requirements":["CORE-06","HELLENIKA-INSTALLER","R41-LIB-19","HELLENIKA-ACCESSIBILITY","R41-LIB-18"],"existing":"R41-LIB-19 retained intro settings and verified local SHA-256 player, original media missing. Existing StartupPresentation15 and ApprovedIntro15 read; App15-preview.svg ca2b7e26b2beb33843add7d0df3abb7aeb8dbae2 retained. Prior responsive candidate R5 cumulative continuity 50858102575: success; Hellenika WPF .NET 11 Windows CI 50858102108: success.","delta":"Extend existing startup settings with never/once/always, legacy migration, independent mute and bounded volume, accessible playback controls, successful-completion-only once state and regression tests; no new player or media admission.","paths":["Hellenika.Desktop.Wpf/Views/StartupPresentation15.cs","Hellenika.Desktop.Wpf/Views/ApprovedIntro15.cs","Hellenika.Desktop.Wpf/App.xaml.cs","docs/USER-GUIDE-EL.md","tests/Hellenika.Tests/StartupPresentation15Tests.cs","CHANGELOG.md"],"preserve":["Exact approved 1.5 logo and existing splash","Hash-verified local-only video and no automatic playback under reduced motion/high contrast","Atomic isolated startup preferences, existing opt-in and installer invocation defaults","Corpus main and current WPF dependency unchanged"],"design":"Existing settings dialog and media controls extended with native WPF controls and theme references; scrollable height for compact displays. Actual before/after screenshots and playback review pending, original media absent.","tests":"Exact current reader head and source anchors checked. Added 10 parameterized/individual preference-policy cases, no real media or profile writes in tests. New Windows CI pending.","limitations":"Original approved R7 media unavailable; controls fail closed until verified import. Once means successful full automatic playback, not skipped playback; this is a chosen policy. Native layout, media, install/rollback and real-content acceptance pending; no release promotion."} -->
