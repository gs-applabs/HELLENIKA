"""Join the four exact release parts, verifying all hashes before atomic replacement."""
import hashlib, json, pathlib, shutil
root = pathlib.Path(__file__).resolve().parents[1]
m = json.loads((root / "data/offline-parts.json").read_text(encoding="utf-8"))
def digest(p):
    with p.open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()
dest = root / m["filename"]
if dest.is_file() and dest.stat().st_size == m["size"] and digest(dest) == m["sha256"]:
    print("Complete audited archive already present")
    raise SystemExit(0)
for part in m["parts"]:
    p = root / part["name"]
    if not p.is_file() or p.stat().st_size != part["size"] or digest(p) != part["sha256"]:
        raise SystemExit("Missing or invalid part: " + p.name)
temp = dest.with_suffix(".zip.tmp")
try:
    with temp.open("wb") as out:
        for part in m["parts"]:
            with (root / part["name"]).open("rb") as src:
                shutil.copyfileobj(src, out, length=1024*1024)
    if temp.stat().st_size != m["size"] or digest(temp) != m["sha256"]:
        raise SystemExit("Reassembled archive verification failed")
    temp.replace(dest)
finally:
    temp.unlink(missing_ok=True)
print("Reassembled audited offline archive:", dest.name)
