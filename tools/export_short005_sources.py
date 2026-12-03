"""SHORT-005: read-only export of candidate editions from a local corpus ZIP.
Usage: python tools/export_short005_sources.py PATH_TO_CORPUS_ZIP OUTPUT_JSON
No downloads, archive extraction, source modification or translation claims.
"""
import json, sys, zipfile, pathlib
IDS = ["qnq-an","qnq-bs","rhq-ad","okq-aa","kau-ac","tyc-bp","tyc-cj","tyc-ch","tyc-bs","iso-aa","iso-ab","ueg-ac","vmw-an","vmw-ap","vmw-aq","vmw-as","vmw-ab","qek-ac","viq-ad","qhc-ab","cto-ag","udm-an","ttm-aa","lke-ac","woy-aa","rrg-bc","rrg-ab","rrg-az","rrg-bm","rrg-ap"]
def main():
    if len(sys.argv) != 3:
        raise SystemExit(__doc__)
    source, output = map(pathlib.Path, sys.argv[1:])
    if output.exists():
        raise SystemExit("Output already exists; refusing overwrite")
    if source.resolve() == output.resolve():
        raise SystemExit("Source and output must differ")
    found, missing = {}, []
    with zipfile.ZipFile(source) as z:
        names = [n for n in z.namelist() if n.startswith("editions/") and n.endswith(".json")]
        for n in names:
            stem = pathlib.PurePosixPath(n).stem
            if stem in IDS or stem.removeprefix("eulogikon-") in IDS:
                ident = stem.removeprefix("eulogikon-")
                if ident in found:
                    raise SystemExit("Ambiguous edition: " + ident)
                found[ident] = {"archive_member": n, "edition": json.loads(z.read(n))}
        missing = [i for i in IDS if i not in found]
    with output.open("x", encoding="utf-8") as f:
        json.dump({"pass":"SHORT-005","audit":"P220/e5ff8ede6d2e","candidate_ids":IDS,"matched":found,"unmatched":missing,"note":"Raw edition export; verify current translation coverage and original content before translating."}, f, ensure_ascii=False, indent=2)
    print(f"Matched {len(found)}/{len(IDS)}; unmatched {len(missing)}")
if __name__ == "__main__":
    main()
