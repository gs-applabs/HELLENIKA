"""Install the exact audited data pack; reject tampered or unrelated archives."""
import hashlib, pathlib, sys, zipfile, shutil
root=pathlib.Path(__file__).resolve().parents[1]
pack=pathlib.Path(sys.argv[1])
with pack.open("rb") as f:
    digest=hashlib.file_digest(f,"sha256").hexdigest()
if digest!="da2923d554fc4bb93363041aefff8c3be517d1bf5b0a09b45a00a955c08cc126":
    raise SystemExit("Data pack SHA256 mismatch")
allowed={"Hellenika.Desktop.Wpf/Data/hellenika-content.zip","Hellenika.Desktop.Wpf/Data/Manuscripts-Volume-A.pdf","Hellenika.Desktop.Wpf/Resources/Hellenika.ico","docs/translation-recovery-report.json","translations/ARISTOTLE_TRANSLATIONS_MASTER.json","docs/MASTER-import-report.json","docs/offline-data-note.txt"}
with zipfile.ZipFile(pack) as z:
    if set(z.namelist())!=allowed or z.testzip() is not None:
        raise SystemExit("Invalid data pack")
    for name in sorted(allowed):
        target=root/name
        target.parent.mkdir(parents=True,exist_ok=True)
        temp=target.with_suffix(target.suffix+".tmp")
        with z.open(name) as f,temp.open("wb") as out: shutil.copyfileobj(f,out)
        temp.replace(target)
with zipfile.ZipFile(root/"Hellenika.Desktop.Wpf/Data/hellenika-content.zip") as z:
    if z.testzip() is not None: raise SystemExit("Corpus CRC failure")
    if sum(n.startswith("editions/") and n.endswith(".json") for n in z.namelist())!=4067:
        raise SystemExit("Unexpected edition count")
print("Audited offline data installed; run Windows production verification.")
