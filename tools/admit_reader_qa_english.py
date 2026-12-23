"""Synchronize only the verified English package declarations in a disposable QA build.
No writes to either checkout, no changes to the corpus owner, no release.
"""
import argparse
import hashlib
import json
from pathlib import Path
import re
import subprocess

def git_bytes(root, spec):
    return subprocess.check_output(["git", "-C", str(root), "show", spec])

def blob_hash(data):
    return hashlib.sha1(f"blob {len(data)}\0".encode()+data).hexdigest()

def prepare(owner, stage):
    owner, stage = owner.resolve(), stage.resolve()
    if owner == stage or owner in stage.parents or stage in owner.parents:
        raise ValueError("QA stage must be outside the owner checkout")
    if (stage/".git").exists() or any((p/".git").exists() for p in stage.parents):
        raise ValueError("QA stage must not be a Git checkout")
    index_path = "data/english-overlays/index.json"
    raw = git_bytes(owner, "HEAD:"+index_path)
    index = json.loads(raw)
    if index.get("format") != "HELLENIKA active English overlay index v1":
        raise ValueError("Unsupported English overlay index")
    packages = index["packages"]
    names = set()
    declarations = []
    verified = []
    for package in packages:
        name = package["file"]
        if not re.fullmatch(r"[A-Za-z0-9][A-Za-z0-9._-]*\.json",name) or name in names:
            raise ValueError("Invalid or duplicate English package: "+name)
        names.add(name)
        path = "data/english-integration-candidates/"+name
        payload = git_bytes(owner,"HEAD:"+path)
        if blob_hash(payload) != package["git_blob"]:
            raise ValueError("English package hash mismatch: "+name)
        verified.append((path,payload))
        declarations.append('    <EmbeddedResource Include="..\\data\\english-integration-candidates\\'+name+'" LogicalName="Hellenika.Translations.English.Packages.'+name+'" />')
    if sum(p["new_en"] for p in packages)!=index["expected_new_en"]:
        raise ValueError("English overlay count mismatch")
    project=stage/"Hellenika.Desktop.Wpf/Hellenika.Desktop.Wpf.csproj"
    text=project.read_text(encoding="utf-8")
    pattern=r'(?m)^    <EmbeddedResource Include="[^"\n]*english-integration-candidates[^"\n]*" LogicalName="Hellenika\.Translations\.English\.Packages\.[^"\n]+" />\n?'
    matches=list(re.finditer(pattern,text))
    if not matches or not declarations:
        raise ValueError("Cannot reconcile existing embedded resource declarations")
    text=re.sub(pattern,"",text)
    anchor='    <EmbeddedResource Include="..\\data\\english-overlays\\index.json" LogicalName="Hellenika.Translations.English.index.json" />'
    if text.count(anchor)!=1:
        raise ValueError("Missing or duplicate index resource declaration")
    text=text.replace(anchor,anchor+"\n"+"\n".join(declarations))
    for path,payload in [(index_path,raw),*verified]:
        destination=stage/path
        if not destination.is_file():
            raise ValueError("Copied QA input missing: "+path)
        destination.write_bytes(payload)
    project.write_text(text,encoding="utf-8")
    return {"scope":"DISPOSABLE QA ONLY","ownerCommit":subprocess.check_output(["git","-C",str(owner),"rev-parse","HEAD"],text=True).strip(),"packages":len(packages),"expectedNewEn":index["expected_new_en"],"indexBlob":blob_hash(raw)}

if __name__=="__main__":
    p=argparse.ArgumentParser()
    p.add_argument("--owner",type=Path,required=True)
    p.add_argument("--stage",type=Path,required=True)
    args=p.parse_args()
    print(json.dumps(prepare(args.owner,args.stage)))
