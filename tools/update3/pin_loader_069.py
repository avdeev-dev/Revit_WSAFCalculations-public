"""Pin the exact live-accepted Revit 2024 Loader 0.6.9 from the 0.7.3 test."""
import json, sys, zipfile, io
from pathlib import Path
from pack import sha, PATHS, BOOTSTRAP, LOADER, CORE, ADDIN
from verify_hot_candidate import require

root=Path(sys.argv[1])/"LOCAL_UPDATE"/"WFAS_Calculations"/"Revit2024"
stem=root/"0.7.3"/"WFAS_Calculations-v0.7.3-Revit2024"
descriptor=stem.with_name(stem.name+"-release.txt").read_bytes()
archive=stem.with_name(stem.name+".zip").read_bytes()
require(sha(descriptor)=="3731a712891a1cb585fa736cfd8dd421294c93163d1c5fda8b6418aa62e433fe","accepted descriptor mismatch")
require(sha(archive)=="2bb39a58edbba56f363be60f96c2ca5937b553e5fae4c68c47790735bbe89f96","accepted archive mismatch")
require(sha((root/"latest.txt").read_bytes())==sha(descriptor),"latest descriptor mismatch")
rows=descriptor.decode("ascii").splitlines()
require(rows[:3]==["WFAS-UPDATE-3-RELEASE-1","v0.7.3","c5f36613ac36e088383edea7ab5fd6088e2f449d"],"source identity")
fields=rows[3].split("|")
require(len(fields)==9 and fields[:3]==["WFAS_Calculations","2024","0.7.3"] and fields[3]==sha(archive) and fields[8]=="2","descriptor fields")
with zipfile.ZipFile(io.BytesIO(archive)) as z:
    require(len(z.namelist())==5 and set(z.namelist())==set(PATHS)|{"SHA256SUMS.txt"} and z.testzip() is None,"archive layout")
    files={p:z.read(p) for p in PATHS}
    expected="".join(sha(files[p])+"|"+p+"\n" for p in sorted(PATHS)).encode("ascii")
    require(sha(z.read("SHA256SUMS.txt"))==sha(expected),"manifest mismatch")
require([sha(files[p]) for p in (LOADER,CORE,BOOTSTRAP)]==[fields[4],fields[5],fields[7]],"component mismatch")
require(sha((sha(files[ADDIN])+"|"+ADDIN+"\n").encode("ascii"))==fields[6],"non-hot digest mismatch")
old=Path("tools/update3/components/Bootstrap-3.0.1/Loader-0.6.8/Revit2024")
pin=json.loads((old/"component.json").read_text())
require(fields[7]==pin["bootstrap_sha256"] and fields[6]==pin["non_hot_sha256"] and fields[4]!=pin["loader_sha256"],"unexpected change")
require(sha((old/Path(BOOTSTRAP).name).read_bytes())==fields[7],"existing Bootstrap mismatch")
meta=dict(pin,loader_version="0.6.9",loader_sha256=fields[4],source_commit=rows[2],source_run=49017262718,source_artifact=16635385342,source_artifact_sha256="04d4a9d48147e684f0cfdfdab143b82424efb028993e31448049344db0344a4d")
meta["files"]={Path(p).name:sha(files[p]) for p in (BOOTSTRAP,LOADER)}
data={Path(p).name:files[p] for p in (BOOTSTRAP,LOADER)}
data["component.json"]=(json.dumps(meta,sort_keys=True,indent=2)+"\n").encode("ascii")
dest=old.parent.parent/"Loader-0.6.9"/"Revit2024"
if dest.exists():
    require(set(p.name for p in dest.iterdir())==set(data),"existing pin layout differs")
    for name,value in data.items(): require(sha((dest/name).read_bytes())==sha(value),"immutable pin differs")
else:
    dest.mkdir(parents=True)
    for name,value in data.items(): (dest/name).write_bytes(value)
for name,value in data.items(): require(sha((dest/name).read_bytes())==sha(value),"readback mismatch")
print("PASS exact accepted Loader 0.6.9 pin",fields[4])
