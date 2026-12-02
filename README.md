<p align="center"><picture><source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/gs-applabs/gs-applabs/main/assets/projects/hellenika-dark.svg"/><source media="(prefers-color-scheme: light)" srcset="https://raw.githubusercontent.com/gs-applabs/gs-applabs/main/assets/projects/hellenika-light.svg"/><img src="https://raw.githubusercontent.com/gs-applabs/gs-applabs/main/assets/projects/hellenika-light.svg" alt="HELLENIKA" width="100%"/></picture></p>

<p align="center"><picture><source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/gs-applabs/gs-applabs/main/assets/buttons/beta-dark.svg"/><source media="(prefers-color-scheme: light)" srcset="https://raw.githubusercontent.com/gs-applabs/gs-applabs/main/assets/buttons/beta-light.svg"/><img src="https://raw.githubusercontent.com/gs-applabs/gs-applabs/main/assets/buttons/beta-light.svg" alt="Beta — content in progress" width="230"/></picture><br/><b>BETA DEVELOPMENT · ΑΝΑΠΤΥΞΗ BETA</b><br/>Συνεχής ενσωμάτωση έργων και μεταφράσεων / Content in continuous development.<br/><sub>No release has been published yet. / Δεν έχει δημοσιευτεί ακόμη έκδοση.</sub></p>

<p align="center"><a href="docs/GS-APP-LABS-FAQ.md">FAQ / Συχνές ερωτήσεις</a> · <a href="../../issues/new/choose">Feedback / Προτάσεις</a></p>

<p align="center"><b>Classical Greek literature</b><br/>Ψηφιακή βιβλιοθήκη αρχαίας ελληνικής γραμματείας και μεταφράσεων.</p>
<p align="center"><a href="../../releases">Releases / Εκδόσεις</a> · <a href="../../issues">Issues</a> · <a href="../../actions">Builds / CI</a></p>


<p align="center"><a href="docs/PRODUCT-EL.md">Ελληνικά</a> · <a href="docs/PRODUCT-EN.md">English</a></p>

<picture><source media="(prefers-color-scheme: dark)" srcset="docs/features-dark.svg"/><source media="(prefers-color-scheme: light)" srcset="docs/features-light.svg"/><img src="docs/features-light.svg" alt="Ancient Greek texts, Parallel reading, Book export" width="100%"/></picture>

## Product showcase / Παρουσίαση προϊόντος

<p align="center"><a href="docs/SHOWCASE.md"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/product-snapshots/Dark-library.webp"/><source media="(prefers-color-scheme: light)" srcset="docs/product-snapshots/Parchment-library.webp"/><img src="docs/product-snapshots/Parchment-library.webp" width="100%" alt="HELLENIKA — original theme-matched UI preview"/></picture></a><br/><sub>Original Light/Dark captures · full gallery includes both / Πραγματικές λήψεις και των δύο θεμάτων.</sub></p>

**[Explore the visual gallery / Εξερεύνηση της συλλογής (15)](docs/SHOWCASE.md)** · [Original snapshots / Αρχικά στιγμιότυπα](docs/product-snapshots/README.md)

<sub>Actual interface with synthetic CI test texts and covers. These images do not depict the complete library or certify translations. / Πραγματική διεπαφή με συνθετικά δοκιμαστικά κείμενα και εξώφυλλα· όχι πλήρης βιβλιοθήκη ή φιλολογική πιστοποίηση. Capture source: `1b3164c7fc51`. This preview may predate the current development branch.</sub>

## Product overview / Επισκόπηση προϊόντος

An offline library of ancient Greek literature, designed for study and parallel reading. / Βιβλιοθήκη αρχαίας ελληνικής γραμματείας για μελέτη και παράλληλη ανάγνωση.

| Area / Ενότητα | Capabilities / Δυνατότητες |
|---|---|
| **Read / Ανάγνωση** | Original texts, modern Greek and English where available / Πρωτότυπο και μεταφράσεις όπου υπάρχουν |
| **Explore / Εξερεύνηση** | Authors, works, collections and search / Συγγραφείς, έργα, συλλογές και αναζήτηση |
| **Publish / Έκδοση** | A5 book layout, local annotations and export / Σελιδοποίηση A5, σημειώσεις και εξαγωγές |

### Technical profile / Τεχνικά στοιχεία

- **Platform / Πλατφόρμα:** Windows x64 · WPF · .NET 11.
- **Status / Κατάσταση:** 1.1.0 BETA per current README. Translation and acceptance testing remain incomplete; not a certified final edition.
- **Documentation / Τεκμηρίωση:** Use the build guide and offline data instructions below.
- **Access / Πρόσβαση:** Public repository, no published release. The MIT licence covers the program code only; see `THIRD_PARTY_NOTICES.md`. / Δημόσιο αποθετήριο, χωρίς δημοσιευμένη έκδοση. Η άδεια MIT καλύπτει μόνο τον κώδικα του προγράμματος.

---

## Full documentation / Αναλυτική τεκμηρίωση

# HELLENIKA — ΕΛΛΗΝΙΚΗ ΓΡΑΜΜΑΤΕΙΑ · 1.1.0 BETA

[![Windows CI](https://github.com/gs-applabs/HELLENIKA/actions/workflows/hellenika-wpf11-ci.yml/badge.svg)](https://github.com/gs-applabs/HELLENIKA/actions/workflows/hellenika-wpf11-ci.yml)

Ανεξάρτητη εφαρμογή Windows για την αρχαία ελληνική γραμματεία. Πλήρης βιβλιοθήκη χωρίς σύνδεση στο διαδίκτυο, με πρωτότυπα κείμενα, νεοελληνικές και αγγλικές αποδόσεις.

*An independent offline classical Greek literature library for Windows. **BETA**, not a certified final edition.*

## Περιεχόμενα / Contents
- [Ελληνικά](#ελληνικά)
- [English](#english)
- [Τεκμηρίωση](#τεκμηρίωση)

## Ελληνικά
### Λειτουργίες
| Ενότητα | Δυνατότητες |
|---|---|
| Βιβλιοθήκη | Πλακίδια εξωφύλλων, κατάλογοι συγγραφέων και έργων, αναζήτηση, φίλτρα, συλλογές |
| Αναγνωστήριο | Αρχαίο, νέα ελληνικά, αγγλικά, παράλληλη ανάγνωση με αρχαίο αριστερά |
| Προσωποποίηση | Φωτεινό, σκούρο και σεπία, σελιδοδείκτες, σημειώσεις, επισημάνσεις |
| Έκδοση βιβλίου | A5, εξώφυλλο, σελίδα τίτλου, περιεχόμενα, κεφαλίδες, οπισθόφυλλο |
| Εξαγωγή | TXT, HTML, EPUB, DOCX, εκτύπωση/PDF μέσω Windows |
| Χειρόγραφα | Ενσωματωμένο PDF χειρογράφων (η διάκριση των τόμων απαιτεί τελική επαλήθευση) |

### Κατάσταση περιεχομένου (26 Νοεμβρίου 2026)
Τα στοιχεία αφορούν το ελεγμένο offline πακέτο, όχι το συνθετικό CI fixture.
| | Σύνολο | Πλήρη |
|---|---:|---:|
| Έργα | 4.067 | — |
| Συγγραφείς | 1.362 | — |
| Νέα ελληνικά | 4.067 | 1.354 |
| Αγγλικά | 4.067 | 1.183 |
| Αριστοτέλης ανά γλώσσα | 5.754 ενότητες | 3.099 |
Οι μεταφράσεις που χρειάζονται φιλολογική επιμέλεια δεν παρουσιάζονται ως οριστικές.

### Εγκατάσταση
Windows x64. Ο στόχος του νέου installer είναι αυτοτελές .NET 11 runtime. Η έκδοση beta δεν έχει ακόμη πιστοποιηθεί με πραγματικό corpus στο νέο repository. Μην χρησιμοποιείτε τα CI fixtures ως πλήρη βιβλιοθήκη. Βλ. [οδηγό build](docs/BUILD-1.1.0-EL.md).

### Απόρρητο
Η ανάγνωση, η αναζήτηση και οι τοπικές εξαγωγές δεν χρειάζονται δίκτυο. Δεν προϋποτίθεται εξωτερικό API μετάφρασης.

## English
The Windows WPF application provides an offline catalogue, parallel Greek/English reading where translations exist, local annotations, collections, cover art, book layout and local exports. The audited corpus contains 4,067 works by 1,362 authors. Translation coverage is incomplete; draft status is preserved. A5 export and all Windows functionality remain subject to beta acceptance testing with real content. Follow the [1.1.0 build guide](docs/BUILD-1.1.0-EL.md).

## Τεκμηρίωση
- [Build και offline δεδομένα](docs/BUILD-1.1.0-EL.md)
- [Εκδοτικές προδιαγραφές](docs/HELLENIKA-BOOK-EDITORIAL-CONTRACT-EL.md)
- [Οδηγός χρήσης](docs/USER-GUIDE-EL.md)
- [Ιστορικό](CHANGELOG.md)
- [Μεταφορά και εκκαθάριση](docs/MIGRATION-EL.md)
- [Άδεια κώδικα](LICENSE) — η άδεια του κώδικα δεν εκχωρεί αυτομάτως δικαιώματα τρίτων για κείμενα, μεταφράσεις ή εικόνες.
- [Ιστότοπος](https://elliniki-grammateia.mistywillow16.chatgpt.site)

Προέλευση κώδικα: [Opsis.UI b9b36fd](https://github.com/gs-applabs/Opsis.UI/commit/b9b36fd4844cf92e21472ec3e0d6bff4ade5062e). Το κοινό OpsisUI διατηρείται ως ανεξάρτητο έργο. Η ενσωματωμένη WPF παλέτα προέρχεται από 0.6.0· δεν δηλώνεται ως πιστοποιημένη 0.6.1.
