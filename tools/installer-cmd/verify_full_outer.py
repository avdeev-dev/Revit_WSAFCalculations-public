#!/usr/bin/env python3
import hashlib,sys,zipfile
from pathlib import PurePosixPath

def main(path):
    with zipfile.ZipFile(path) as z:
        if z.testzip() is not None: raise ValueError("Outer ZIP CRC failure")
        names=z.namelist()
        if len(names)!=len(set(names)): raise ValueError("Duplicate ZIP entry")
        files={}
        for name in names:
            p=PurePosixPath(name)
            if p.is_absolute() or ".." in p.parts: raise ValueError("Unsafe ZIP path: "+name)
            if name.endswith("/"):
                if z.getinfo(name).file_size!=0: raise ValueError("Nonempty directory entry")
                continue
            if p.suffix.lower() in {".bat",".cmd",".exe",".msi",".ps1",".vbs",".js",".scr",".com"}:
                raise ValueError("Unexpected executable/script: "+name)
            files[name]=z.read(name)
        required={
            "CMD-INSTALL-RU.txt","README-RU.txt","BUILD_INFO.txt","revit_version.txt","SHA256SUMS.txt",
            "PAYLOAD/WFAS_Calculations.addin",
            "PAYLOAD/WFAS_Calculations/WFAS.Calculations.Loader.dll",
            "PAYLOAD/WFAS_Calculations/WFAS.Calculations.Core.dll",
        }
        if set(files)!=required: raise ValueError("Package file allowlist mismatch")
        rows=files["SHA256SUMS.txt"].decode("ascii").splitlines()
        seen=set()
        for row in rows:
            digest,rel=row.split("|",1);rel=rel.replace("\\","/")
            if rel in seen or rel not in files or hashlib.sha256(files[rel]).hexdigest()!=digest.lower():
                raise ValueError("SHA256 mismatch: "+rel)
            seen.add(rel)
        if seen!=required-{"SHA256SUMS.txt"}: raise ValueError("SHA256 inventory incomplete")
        build=files["BUILD_INFO.txt"]
        for marker in (b"Product=WFAS_Calculations",b"InstallMode=FullInstall CMD",
                       b"HotUpdate=not included",b"EmployeeRollout=false",b"EmployeeScripts=none"):
            if marker not in build: raise ValueError("Missing build marker: "+marker.decode("ascii"))
        if b"CMD full-install candidate" not in files["CMD-INSTALL-RU.txt"]:
            raise ValueError("Wrong CMD guide identity")
        if b"WFAS-UPDATE-3-RELEASE-1" in b"".join(files.values()):
            raise ValueError("Update3 seed data must not be in full-install package")
    print("PASS WFAS_Calculations full-install CMD package: "+path)

if __name__=="__main__":
    if len(sys.argv)!=2: raise SystemExit("verify_full_outer.py installer.zip")
    main(sys.argv[1])
