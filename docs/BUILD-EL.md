# Παραγωγή HELLENIKA BETA
Απαιτούνται Windows x64, .NET 11 SDK και Python 3.12+. Η κανονική έκδοση χρησιμοποιεί το πλήρες αρχείο HELLENIKA-1.0.5-BETA-offline-data.zip (206083454 bytes, SHA256 da2923d554fc4bb93363041aefff8c3be517d1bf5b0a09b45a00a955c08cc126).
Το μεγάλο αρχείο είναι ξεχωριστό από τον κώδικα λόγω ορίου GitHub 100 MB/αρχείο. Ανεβάστε το ως ιδιωτικό release asset (όχι Git blob), χωρίς να δημοσιεύσετε μη ελεγμένα δικαιώματα περιεχομένου. Αποσυμπιέστε στη ρίζα του repo. Περιλαμβάνει την πραγματική βιβλιοθήκη, πρωτότυπο εικονίδιο, MASTER και αναφορές. Το μικρό εικονίδιο του Git είναι προσωρινή παραλλαγή CI. Το PDF A είναι συνενωμένο χειρόγραφο· η απουσία χωριστού PDF B δεν πιστοποιεί δύο χωριστούς τόμους.

```powershell
python tools/prepare_offline.py HELLENIKA-1.0.5-BETA-offline-data.zip
dotnet restore Hellenika.Desktop.Wpf/Hellenika.Desktop.Wpf.csproj -r win-x64
dotnet publish Hellenika.Desktop.Wpf/Hellenika.Desktop.Wpf.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=None -o dist
Copy-Item dist/Hellenika.Desktop.Wpf.exe dist/HELLENIKA-1.0.5-BETA.exe
python tests/append_overlay.py --exe dist/HELLENIKA-1.0.5-BETA.exe --corpus Hellenika.Desktop.Wpf/Data/hellenika-content.zip --pdf-a Hellenika.Desktop.Wpf/Data/Manuscripts-Volume-A.pdf --pdf-b Hellenika.Desktop.Wpf/Data/Manuscripts-Volume-A.pdf
$r = Start-Process dist/HELLENIKA-1.0.5-BETA.exe -ArgumentList '--verify-production' -Wait -PassThru
if ($r.ExitCode -ne 0) { throw 'Production verification failed' }
Get-FileHash dist/HELLENIKA-1.0.5-BETA.exe -Algorithm SHA256
```
Το publish με ενσωματωμένο corpus και overlay μπορεί να αυξήσει το μέγεθος. Πριν από διανομή απαιτείται έλεγχος πραγματικού περιεχομένου, εκκίνησης, εκτυπώσεων, εξαγωγών και χρήσης πόρων. Η ροή CI με fixture δεν είναι πιστοποίηση παραγωγής. Το όνομα BETA είναι υποχρεωτικό.
