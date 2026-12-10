"""Windows CMD integration test for WFAS_Calculations full installation (no Update3/hot update)."""
import hashlib,os,shutil,subprocess,sys,tempfile,zipfile
import xml.etree.ElementTree as ET
from pathlib import Path,PurePosixPath

FORBIDDEN={".bat",".cmd",".ps1",".exe",".msi",".vbs",".js",".scr",".com"}

def require(ok,label):
    if not ok: raise AssertionError(label)
    print("PASS Calculations full-install CMD:",label)

def section(lines,start,end):
    a=lines.index(start);b=lines.index(end,a+1)
    return lines[a+1:b]

def run_cmd(tmp,commands,env):
    script=tmp/"ci-only-command-test.cmd"
    script.write_text("@echo off\r\n"+"\r\n".join(commands)+"\r\necho CMD_TEST_END\r\n",encoding="utf-8")
    result=subprocess.run(["cmd.exe","/d","/c",str(script)],env=env,capture_output=True,timeout=60)
    output=(result.stdout+result.stderr).decode("utf-8",errors="replace")
    if result.returncode!=0: raise RuntimeError("CMD test failed: "+str(result.returncode)+"\n"+output)
    return output

def main(archive,year,version):
    if os.name!="nt": raise RuntimeError("Full-install CMD test requires Windows")
    folder="WFAS_Calculations";loader="WFAS.Calculations.Loader.dll";core="WFAS.Calculations.Core.dll"
    with tempfile.TemporaryDirectory(prefix="WFAS Calculations Full CMD ") as raw:
        tmp=Path(raw);package=tmp/"package";package.mkdir()
        with zipfile.ZipFile(archive) as z:
            require(z.testzip() is None,"outer ZIP CRC")
            names=z.namelist()
            require(len(names)==len(set(names)),"unique ZIP entries")
            for name in names:
                p=PurePosixPath(name)
                require(not p.is_absolute() and ".." not in p.parts,"safe ZIP path "+name)
                require(p.suffix.lower() not in FORBIDDEN,"no script or EXE "+name)
            z.extractall(package)
        required=["CMD-INSTALL-RU.txt","README-RU.txt","BUILD_INFO.txt","revit_version.txt","SHA256SUMS.txt",
                  f"PAYLOAD/{folder}.addin",f"PAYLOAD/{folder}/{loader}",f"PAYLOAD/{folder}/{core}"]
        for rel in required: require((package/Path(rel)).is_file(),"required file "+rel)
        require(not (package/"PAYLOAD"/folder/"seed.zip").exists(),"no Update3 seed")
        require(not (package/"PAYLOAD"/folder/"WFAS.Calculations.Bootstrap.dll").exists(),"no Update3 Bootstrap")
        build=(package/"BUILD_INFO.txt").read_text(encoding="ascii")
        for marker in (f"Product={folder}",f"Version={version}",f"Revit={year}","InstallMode=FullInstall CMD",
                       "HotUpdate=not included","EmployeeRollout=false","EmployeeScripts=none"):
            require(marker in build,"build marker "+marker)
        require((package/"revit_version.txt").read_text(encoding="ascii").strip()==year,"target Revit year")
        readme=(package/"README-RU.txt").read_text(encoding="utf-8-sig")
        require(f"Revit{year}\\WFAS_Calculations" in readme,"README has exact target year")
        require("__REVIT_YEAR__" not in readme,"README has no unresolved year token")
        sums={}
        for row in (package/"SHA256SUMS.txt").read_text(encoding="ascii").splitlines():
            digest,rel=row.split("|",1);rel=rel.replace("\\","/")
            require(len(digest)==64 and all(c in "0123456789abcdefABCDEF" for c in digest),"SHA format "+rel)
            require(rel not in sums,"unique SHA row "+rel);sums[rel]=digest.lower()
        actual={p.relative_to(package).as_posix():p for p in package.rglob("*") if p.is_file() and p.name!="SHA256SUMS.txt"}
        require(set(actual)==set(sums),"complete SHA inventory")
        for rel,path in actual.items(): require(hashlib.sha256(path.read_bytes()).hexdigest()==sums[rel],"SHA256 "+rel)
        manifest=ET.fromstring((package/"PAYLOAD"/(folder+".addin")).read_bytes())
        assembly=next((x.text for x in manifest.iter() if x.tag.lower()=="assembly"),"")
        require((assembly or "").replace("/","\\")==folder+"\\"+loader,"addin points to product Loader")
        guide=(package/"CMD-INSTALL-RU.txt").read_text(encoding="utf-8-sig");lines=guide.splitlines()
        base=section(lines,"REM BEGIN CMD","REM BEGIN PREFLIGHT")
        preflight=section(lines,"REM BEGIN PREFLIGHT","REM END PREFLIGHT")
        install=section(lines,"REM BEGIN INSTALL","REM END INSTALL")
        activate=section(lines,"REM BEGIN ACTIVATE","REM END ACTIVATE")
        require(base and preflight and install and activate,"guide command sections")
        require(('set "WFAS_YEAR='+year+'"') in base,"exact Revit year in guide")
        hash_lines=[line for line in lines if line.lower().startswith("certutil -hashfile ")]
        require(len(hash_lines)==3,"three SHA256 commands")
        targets=[f'"%WFAS_SOURCE%\\PAYLOAD\\{folder}.addin"',
                 f'"%WFAS_SOURCE%\\PAYLOAD\\{folder}\\{loader}"',
                 f'"%WFAS_SOURCE%\\PAYLOAD\\{folder}\\{core}"']
        for target in targets: require(any(target in line for line in hash_lines),"SHA256 target "+target)
        all_commands=base+preflight+install+activate
        require(not any(chr(36)+"{" in line for line in lines),"no unresolved template placeholders")
        require(not any("&" in line for line in all_commands),"one command per line")
        require(not any(line.strip().lower().startswith(("del ","erase ","rd /s","rmdir /s")) for line in all_commands),"no destructive delete commands")
        require(not any(line.strip().lower().startswith(("copy /y","move /y")) for line in all_commands),"no forced overwrite")
        move_targets=[(i,line.strip().split('"')[3].lower()) for i,line in enumerate(activate)
                      if line.strip().lower().startswith("move ") and len(line.strip().split('"'))>3]
        folder_move=next(i for i,target in move_targets if target.endswith("\\"+folder.lower()))
        manifest_move=next(i for i,target in move_targets if target.endswith("\\"+folder.lower()+".addin"))
        require(folder_move<manifest_move,"manifest activates after Loader/Core folder")
        share=tmp/"server share";product_root=share/f"Revit{year}"/folder;shutil.copytree(package,product_root)
        appdata=tmp/"Roaming";local=tmp/"Local";programdata=tmp/"ProgramData";temp=tmp/"Temp"
        for p in (appdata,local,programdata,temp): p.mkdir()
        dest=appdata/"Autodesk"/"Revit"/"Addins"/year;dest.mkdir(parents=True)
        shared=programdata/"Autodesk"/"Revit"/"Addins"/year;shared.mkdir(parents=True)
        sibling=dest/"OtherPlugin.addin";sibling.write_text("other product",encoding="ascii")
        env=dict(os.environ,APPDATA=str(appdata),LOCALAPPDATA=str(local),PROGRAMDATA=str(programdata),TEMP=str(temp))
        server_literal=r"\\SERVER\WFAS\InitialInstall";replacement=str(share)
        commands=[line.replace(server_literal,replacement) for line in base+preflight]
        update3=local/"WFAS"/"Update3"/folder/year;update3.mkdir(parents=True)
        output=run_cmd(tmp,commands,env)
        require("STOP: experimental Update3 store exists" in output,"experimental Update3 store blocks full-install mixing")
        shutil.rmtree(update3)
        global_manifest=shared/(folder+".addin");global_manifest.write_text("global install",encoding="ascii")
        output=run_cmd(tmp,commands,env)
        require("STOP: global addin manifest exists" in output,"global install blocks")
        require(global_manifest.read_text(encoding="ascii")=="global install","global file untouched")
        global_manifest.unlink()
        user_folder=dest/folder;user_folder.mkdir()
        output=run_cmd(tmp,commands,env)
        require("STOP: user plugin folder already exists" in output,"existing user folder blocks")
        user_folder.rmdir()
        user_manifest=dest/(folder+".addin");user_manifest.write_text("existing",encoding="ascii")
        output=run_cmd(tmp,commands,env)
        require("STOP: user addin manifest already exists" in output,"existing user manifest blocks")
        require(user_manifest.read_text(encoding="ascii")=="existing","existing user manifest untouched")
        user_manifest.unlink()
        all_commands=[line.replace(server_literal,replacement) for line in base+preflight+install+activate]
        output=run_cmd(tmp,all_commands,env)
        require("1 file(s) copied" in output.lower(),"CMD copied payload")
        install_dir=dest/folder;addin=dest/(folder+".addin")
        require(addin.read_bytes()==(product_root/"PAYLOAD"/(folder+".addin")).read_bytes(),"manifest exact")
        require({p.name for p in install_dir.iterdir()}=={loader,core},"only Loader and Core installed")
        for name in (loader,core): require((install_dir/name).read_bytes()==(product_root/"PAYLOAD"/folder/name).read_bytes(),"exact DLL "+name)
        require(sibling.read_text(encoding="ascii")=="other product","sibling add-in untouched")
        require(not any(p.name.startswith(".WFAS_CMD_FullInstall_Calculations_") for p in dest.iterdir()),"staging cleaned")
        output=run_cmd(tmp,commands,env)
        require("STOP: user addin manifest already exists" in output,"repeat installation blocked")
        require(addin.exists(),"repeat install preserves installed manifest")

if __name__=="__main__":
    if len(sys.argv)!=4: raise SystemExit("test_cmd_full_install.py archive year version")
    main(*sys.argv[1:])
