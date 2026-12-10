#!/usr/bin/env python3
"""Verify the employee-facing, non-executable Update 2.1 CMD migration payload."""
import hashlib
import sys
import xml.etree.ElementTree as ET
from pathlib import Path
import zipfile

FORBIDDEN={".bat",".cmd",".ps1",".exe",".msi",".vbs",".js",".scr",".com"}

def require(value,label):
    if not value: raise AssertionError(label)
    print("PASS CMD migration:",label)

def section(text,start,end):
    a=text.index(start)+len(start)
    b=text.index(end,a)
    return text[a:b]

def main(root,year,channel):
    root=Path(root)
    require(year in {"2024","2025","2026","2027"},"supported Revit year")
    require(channel in {"Stable","Alpha"},"known channel")
    files={p.relative_to(root).as_posix():p for p in root.rglob("*") if p.is_file()}
    required={
        "WFAS_Calculations.addin",
        "WFAS_Calculations/WFAS.Calculations.Bootstrap.dll",
        "WFAS_Calculations/seed.zip",
        "WFAS_Calculations/seed-release.txt",
        "CMD-INSTALL-RU.txt","CMD-MIGRATION-RU.txt","README-RU.txt",
        "BUILD_INFO.txt","revit_version.txt","SHA256SUMS.txt"
    }
    if channel=="Alpha": required.add("WFAS_Calculations/seed-alpha.opt-in")
    require(set(files)==required,"exact migration payload allowlist")
    require(all(Path(p).suffix.lower() not in FORBIDDEN for p in files),"no executable or script")
    require(files["revit_version.txt"].read_text("ascii").strip()==year,"target Revit year")
    build=files["BUILD_INFO.txt"].read_text("ascii")
    for marker in (f"Product=WFAS_Calculations",f"Revit={year}",f"Channel={channel}",
                   "BootstrapVersion=2.1.0","DefaultChannel=Stable","EmployeeRollout=false",
                   "InstallMode=Update2.1 Bootstrap migration"):
        require(marker in build,"build marker "+marker)
    manifest=ET.parse(files["WFAS_Calculations.addin"]).getroot()
    values={node.tag:node.text for node in manifest.iter()}
    require(values.get("Assembly")==r"WFAS_Calculations\WFAS.Calculations.Bootstrap.dll","addin loads Bootstrap from WFAS_Calculations folder")
    require(values.get("FullClassName")=="WFAS.Calculations.Bootstrap.BootstrapApp","addin starts Bootstrap application")
    sums={}
    for line in files["SHA256SUMS.txt"].read_text("ascii").splitlines():
        digest,rel=line.split("|",1)
        rel=rel.replace("\\","/")
        require(len(digest)==64 and all(c in "0123456789abcdefABCDEF" for c in digest),"SHA format "+rel)
        require(rel not in sums,"unique SHA row "+rel)
        sums[rel]=digest.lower()
    actual=set(files)-{"SHA256SUMS.txt"}
    require(set(sums)==actual,"complete SHA256 inventory")
    for rel in actual:
        require(hashlib.sha256(files[rel].read_bytes()).hexdigest()==sums[rel],"SHA256 "+rel)
    with zipfile.ZipFile(files["WFAS_Calculations/seed.zip"]) as z:
        require(z.testzip() is None,"seed ZIP CRC")
        names=set(z.namelist())
        required_seed={"bootstrap/WFAS.Calculations.Bootstrap.dll",
                       "version/WFAS.Calculations.Loader.dll",
                       "version/WFAS.Calculations.Core.dll",
                       "WFAS_Calculations.addin","SHA256SUMS.txt"}
        require(names==required_seed,"seed exact Update2 package layout")
        require(not any(Path(p).suffix.lower() in FORBIDDEN for p in names),"seed has no scripts or EXE")
    install=files["CMD-INSTALL-RU.txt"].read_text("utf-8-sig")
    migration=files["CMD-MIGRATION-RU.txt"].read_text("utf-8-sig")
    for guide,name in ((install,"clean install"),(migration,"legacy migration")):
        require(f"WFAS_YEAR={year}" in guide,"guide target year "+name)
        require("__REVIT_YEAR__" not in guide,"no year placeholder "+name)
        commands=guide.split("REM BEGIN CMD",1)[1]
        require("REM BEGIN PREFLIGHT" in commands,"preflight section "+name)
        require("REM BEGIN ACTIVATE" in commands,"activation section "+name)
        require(not any(x in commands.lower() for x in ("del ","erase ","rd /s","rmdir /s","copy /y","move /y")),"non-destructive commands "+name)
    install_moves=section(install,"REM BEGIN ACTIVATE","REM END ACTIVATE")
    require(install_moves.index("WFAS_Calculations\"") < install_moves.index("WFAS_Calculations.addin\""),"clean install activates manifest last")
    migration_moves=section(migration,"REM BEGIN ACTIVATE","REM END ACTIVATE")
    backup_index=migration_moves.index('move "%WFAS_DEST%\\WFAS_Calculations.addin" "%WFAS_BACKUP%"')
    new_manifest_index=migration_moves.index('move "%WFAS_STAGE%\\WFAS_Calculations.addin" "%WFAS_DEST%\\WFAS_Calculations.addin"')
    require(backup_index<new_manifest_index,"legacy manifest backup precedes Bootstrap manifest")
    require("WFAS_Calculations.addin.legacy.bak" in migration and "WFAS_Calculations.addin.legacy.bak" not in [p for p in files],"legacy backup is outside .addin scan")
    if channel=="Alpha":
        require(files["WFAS_Calculations/seed-alpha.opt-in"].read_text("ascii").strip()=="Alpha","explicit Alpha opt-in marker")
    print("PASS Update 2.1 CMD migration payload:",root)

if __name__=="__main__":
    if len(sys.argv)!=4: raise SystemExit("test_cmd_guides.py migration_folder year channel")
    main(*sys.argv[1:])
