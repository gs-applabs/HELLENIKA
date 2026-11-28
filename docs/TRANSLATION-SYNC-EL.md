# Ενιαίο MASTER μεταφράσεων — P87

## Επαληθευμένη κατάσταση 28/11/2026

- P87, SHA-256 `6a7fb8006d924950c1b9fbc352fd7f274de231aed34fd08a4ee4bb5a73818591`, 37.340.141 bytes.
- 40.773 EL, 51.340 EN, 1.384 εκδόσεις, 4.067 έργα στον κατάλογο.
- Αριστοτέλης: 4.063 EL / 5.754, 3.291 EN, 1.586 εγγραφές στο Aristotle MASTER.
- Διασταυρώθηκαν και τα 22 παλαιότερα διαθέσιμα MASTER (αρχείο 042240 και P66–P86). Όλα τα προϋπάρχοντα κείμενα και εγγραφές διατηρούνται. Έλεγχοι CRC, SHA-256, αντιστοίχισης και κάλυψης πέρασαν.
- Δημιουργήθηκε το τοπικό Git bundle `HELLENIKA-TRANSLATIONS-P87.bundle` με commit `c4c1c3ca872d70d74c4ede61cb68195e23b1e001`. Δοκιμάστηκε fetch/cherry-pick σε ανεξάρτητο τοπικό αποθετήριο και τα bytes του MASTER συμφωνούν. **Το bundle/ZIP δεν έχει μεταφορτωθεί στον απομακρυσμένο server.** Το checkpoint παραμένει LOCAL_VALIDATED_NOT_UPLOADED / NOT_IMPORTED μέχρι να γίνει η πραγματική εισαγωγή.

## Δημοσίευση στο Git

Από καθαρό, ενημερωμένο clone του gs-applabs/HELLENIKA (main), με Python 3.11+ και κανονική Git πρόσβαση:
```powershell
python tools/publish_translation_master.py "C:\path\HELLENIKA-TRANSLATIONS-MASTER-P87.zip" --push
```
Η εντολή χρησιμοποιεί τον ήδη υπάρχοντα αυστηρό importer, επαληθεύει SHA-256, κάλυψη, pass και το origin, αντιγράφει το ένα μοναδικό ZIP στο `data/translation-master.zip`, καταχωρίζει το αρχείο και το checkpoint σε commit, ελέγχει τα bytes του commit και επιχειρεί κανονικό push χωρίς force. Δεν αντικαθιστά διαφορετικό MASTER χωρίς συμφιλίωση. Χωρίς --push γίνεται μόνο τοπικό commit. Εναλλακτικά, το bundle μπορεί να εισαχθεί με git fetch και cherry-pick· σε αυτή την περίπτωση η κατάσταση checkpoint πρέπει να ενημερωθεί μετά την επαλήθευση.

## Ενσωμάτωση στο offline corpus

Το MASTER περιέχει τις μεταφράσεις, όχι το πλήρες αρχαίο corpus, τα εξώφυλλα ή τα χειρόγραφα. Το πραγματικό corpus πρέπει να είναι διαθέσιμο. Ο υπάρχων importer δημιουργεί ξεχωριστό staged ZIP:
```powershell
python tools/import_translation_master.py data/translation-master.zip --corpus Hellenika.Desktop.Wpf/Data/hellenika-content.zip --output hellenika-content-staged.zip
```
Αν το αρχικό corpus διαφέρει από το pinned hash, χρήση --allow-rebase μόνο μετά τη διασταύρωση. Ο importer εξακολουθεί να απαιτεί ακριβές hash αρχαίου ανά ref και καμία σύγκρουση τιμών. Η εντολή δημοσίευσης δέχεται επίσης --corpus και --output για ταυτόχρονη ασφαλή παραγωγή staged corpus. Μετά από έλεγχο του πραγματικού staged corpus, διατηρείται αντίγραφο ασφαλείας, ενημερώνονται τα production manifests και εκτελούνται production verification/build/smoke tests πριν από διανομή. Μην αλλάζετε production hash για δεδομένα που δεν έχουν εισαχθεί.

## Μόνιμος κανόνας

- Ένα μοναδικό MASTER στο Git, χωρίς διαδοχικά διπλότυπα ZIP.
- Διπλές εγγραφές, SHA-256 mismatch και συγκρούσεις σταματούν την εισαγωγή. Δεν αντικαθίστανται αρχαία χωρία, αγγλικές αποδόσεις, εναλλακτικές εκδόσεις, επιμελημένα κείμενα ή εικόνες.
- Τα προσχέδια δεν παρουσιάζονται ως τελικά. Η παλαιά απόδοση ολόκληρης της Απολογίας Σωκράτους χωρίς αντιστοίχιση ενότητας διατηρείται χωρίς να προσμετράται ως ενότητα.
- Επόμενο χωρίο Αριστοτέλη: Φυσικά Προβλήματα, ref 18 (867b). Πρώτα πλήρης νεοελληνική κάλυψη, μετά αγγλική.
- Δεν έχει πραγματοποιηθεί production import ή Windows build με P87. Η νέα εντολή δημοσίευσης δεν έχει εκτελεστεί σε πραγματικό δικτυωμένο clone.
