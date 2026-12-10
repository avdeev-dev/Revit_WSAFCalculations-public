using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using WFAS.HotUpdate;

namespace WFAS.Calculations
{
    // WFAS-SIMPLE-1 local publisher queue. The receipt is external to the ZIP;
    // exact package, loader, active core and candidate core bytes are rechecked
    // during Revit Idling before Dispatch loads the candidate.
    internal static class HotUpdateQueue
    {
        const long MaxPackage=100L*1024*1024;
        const int MaxSmall=8192;
        static int running;
        sealed class Request
        {
            internal string Id,CoreHash,PackageHash,Version,Channel;
        }
        sealed class Package
        {
            internal byte[] Core,Loader,Addin;
        }
        static string Root(string year)=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WFAS_Calculations","HotUpdate",year);
        static void Ordinary(string path)
        {
            for(string p=Path.GetFullPath(path);!string.IsNullOrEmpty(p);p=Path.GetDirectoryName(p))
                if((File.Exists(p)||Directory.Exists(p))&&(File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)
                    throw new InvalidDataException("Путь содержит ссылку или точку повторного анализа.");
        }
        static byte[] ReadBounded(string path,int limit)
        {
            Ordinary(path);
            using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                if(f.Length<=0||f.Length>limit)throw new InvalidDataException("Размер файла превышает лимит.");
                var bytes=new byte[(int)f.Length];int offset=0;
                while(offset<bytes.Length){int n=f.Read(bytes,offset,bytes.Length-offset);if(n==0)throw new EndOfStreamException();offset+=n;}
                if(f.ReadByte()!=-1)throw new InvalidDataException("Файл изменился во время чтения.");
                return bytes;
            }
        }
        static string Hash(byte[] bytes)
        {
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
        }
        static string HashFile(string path)
        {
            Ordinary(path);
            using(var input=File.OpenRead(path))
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","");
        }
        static Request Parse(byte[] bytes)
        {
            if(bytes==null||bytes.Length==0||bytes.Length>512||bytes.Any(x=>x>127))throw new InvalidDataException("Размер или кодировка запроса.");
            string text=Encoding.ASCII.GetString(bytes);
            if(!text.EndsWith("\n",StringComparison.Ordinal)||text.Contains("\r"))throw new InvalidDataException("Формат запроса.");
            var rows=text.Split('\n');
            Guid id;Version version;
            if(rows.Length!=6||rows[5]!=""||!Guid.TryParseExact(rows[0],"N",out id)||id==Guid.Empty||id.ToString("N")!=rows[0]||
                !Regex.IsMatch(rows[1],@"\A[0-9A-F]{64}\z")||!Regex.IsMatch(rows[2],@"\A[0-9A-F]{64}\z")||
                !Version.TryParse(rows[3],out version)||version.Revision!=-1||version.Build<0||version.ToString(3)!=rows[3]||
                (rows[4]!="Alpha"&&rows[4]!="Stable"))throw new InvalidDataException("Некорректный WFAS-SIMPLE запрос.");
            return new Request{Id=rows[0],CoreHash=rows[1],PackageHash=rows[2],Version=rows[3],Channel=rows[4]};
        }
        static byte[] ReadEntry(ZipArchiveEntry entry,int limit)
        {
            if(entry.Length<=0||entry.Length>limit)throw new InvalidDataException("Размер файла пакета.");
            using(var input=entry.Open())
            using(var output=new MemoryStream())
            {
                byte[] buffer=new byte[81920];int n;long total=0;
                while((n=input.Read(buffer,0,buffer.Length))>0){total+=n;if(total>limit)throw new InvalidDataException("Файл пакета слишком большой.");output.Write(buffer,0,n);}
                if(total!=entry.Length)throw new InvalidDataException("Неполная запись ZIP.");
                return output.ToArray();
            }
        }
        static string Normalize(string path)=>path.Replace('\\','/');
        static Package VerifyPackage(byte[] archive,string year,byte[] installedLoader,byte[] installedAddin,Request request)
        {
            if(archive==null||archive.Length==0||archive.Length>MaxPackage||Hash(archive)!=request.PackageHash)
                throw new InvalidDataException("SHA256 ZIP не совпадает с запросом.");
            var required=new HashSet<string>(new[]{
                "WFAS_Calculations/WFAS.Calculations.Core.dll",
                "WFAS_Calculations/WFAS.Calculations.Loader.dll",
                "WFAS_Calculations.addin","INSTALL.bat","revit_version.txt","SHA256SUMS.txt"
            },StringComparer.Ordinal);
            var files=new Dictionary<string,byte[]>(StringComparer.Ordinal);
            using(var memory=new MemoryStream(archive,false))
            using(var zip=new ZipArchive(memory,ZipArchiveMode.Read))
            {
                foreach(var entry in zip.Entries)
                {
                    string name=Normalize(entry.FullName);
                    if(name.EndsWith("/",StringComparison.Ordinal))
                    {
                        if(name!="WFAS_Calculations/"||entry.Length!=0)throw new InvalidDataException("Неожиданный каталог ZIP.");
                        continue;
                    }
                    if(!required.Contains(name)||files.ContainsKey(name))throw new InvalidDataException("Неожиданный или повторный файл ZIP: "+name);
                    files.Add(name,ReadEntry(entry,name=="SHA256SUMS.txt"?MaxSmall:(int)SimpleUpdateApproval.MaxDll));
                }
            }
            if(files.Count!=required.Count)throw new InvalidDataException("Неполный пакет горячего обновления.");
            if(Encoding.ASCII.GetString(files["revit_version.txt"]).Trim()!=year)throw new InvalidDataException("Пакет предназначен для другого года Revit.");
            var sumsText=Encoding.ASCII.GetString(files["SHA256SUMS.txt"]);
            if(sumsText.Any(c=>c>127)||!sumsText.EndsWith("\n",StringComparison.Ordinal)||sumsText.Contains("\r"))
                throw new InvalidDataException("Некорректный SHA256SUMS.");
            var expected=new HashSet<string>(required.Where(x=>x!="SHA256SUMS.txt"),StringComparer.Ordinal);
            foreach(string line in sumsText.Split('\n').Where(x=>x.Length>0))
            {
                int sep=line.IndexOf('|');if(sep!=64)throw new InvalidDataException("Строка SHA256SUMS.");
                string digest=line.Substring(0,sep),path=Normalize(line.Substring(sep+1));
                if(!Regex.IsMatch(digest,@"\A[0-9A-Fa-f]{64}\z")||!expected.Remove(path)||Hash(files[path])!=digest.ToUpperInvariant())
                    throw new InvalidDataException("Контрольная сумма пакета не совпадает: "+path);
            }
            if(expected.Count!=0)throw new InvalidDataException("SHA256SUMS не содержит все файлы.");
            var loader=files["WFAS_Calculations/WFAS.Calculations.Loader.dll"];
            var addin=files["WFAS_Calculations.addin"];
            if(!loader.SequenceEqual(installedLoader))throw new InvalidDataException("Загрузчик изменился. Требуется полная установка при закрытом Revit.");
            if(!addin.SequenceEqual(installedAddin))throw new InvalidDataException("Манифест Revit изменился. Требуется полная установка.");
            var core=files["WFAS_Calculations/WFAS.Calculations.Core.dll"];
            if(Hash(core)!=request.CoreHash)throw new InvalidDataException("SHA256 ядра не совпадает с запросом.");
            return new Package{Core=core,Loader=loader,Addin=addin};
        }
        static bool SafeIdle(UIApplication ui)
        {
            if(ui==null||System.Diagnostics.Process.GetProcessesByName("Revit").Length!=1)return false;
            var doc=ui.ActiveUIDocument==null?null:ui.ActiveUIDocument.Document;
            if(doc!=null&&doc.IsModifiable)return false;
            if(System.Windows.Forms.Application.OpenForms.Cast<System.Windows.Forms.Form>().Any(x=>x.Visible))return false;
            var app=System.Windows.Application.Current;
            if(app!=null&&app.Windows.Cast<System.Windows.Window>().Any(x=>x.IsVisible&&
                (x.GetType().Namespace??"").StartsWith("WFAS.Calculations",StringComparison.Ordinal)))return false;
            return true;
        }
        static void WriteStatus(string root,Request request,string state,string detail)
        {
            string path=Path.Combine(root,"status_"+request.Id+".txt"),temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            string text=state+"\n"+request.Version+"\n"+request.CoreHash+"\n"+(detail??"")+"\n";
            try
            {
                using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {var bytes=Encoding.UTF8.GetBytes(text);f.Write(bytes,0,bytes.Length);f.Flush(true);}
                if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
            }
            finally{if(File.Exists(temp))File.Delete(temp);}
        }
        static void Process(string root,string year,Request request)
        {
            string job=Path.Combine(root,request.Id);
            string packagePath=Path.Combine(job,"package.zip");
            byte[] archive=ReadBounded(packagePath,(int)MaxPackage);
            string loaderPath=typeof(App).Assembly.Location;
            string addinPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Autodesk","Revit","Addins",year,"WFAS_Calculations.addin");
            byte[] loader=ReadBounded(loaderPath,(int)SimpleUpdateApproval.MaxDll);
            byte[] addin=ReadBounded(addinPath,64*1024);
            var package=VerifyPackage(archive,year,loader,addin,request);
            string baselinePath=Dispatch.Active??Dispatch.Initial;
            byte[] active=ReadBounded(baselinePath,(int)SimpleUpdateApproval.MaxDll);
            byte[] baselineCopy=ReadBounded(Path.Combine(job,"baseline.dll"),(int)SimpleUpdateApproval.MaxDll);
            if(!baselineCopy.SequenceEqual(active))throw new InvalidDataException("Базовое ядро изменилось после проверки в Developer Center.");
            string channel=WFAS.HotUpdate.PublicReleaseCatalog.LocalChannel(WFAS.HotUpdate.PublicProduct.Calculations,year).ToString();
            if(channel!=request.Channel)throw new InvalidDataException("Канал Revit не совпадает с каналом подтверждённого пакета.");
            var approval=SimpleApprovalStore.Read(root,request.Id);
            Version activeVersion=AssemblyName.GetAssemblyName(baselinePath).Version;
            Version candidateVersion=new Version(request.Version+".0");
            approval.Require("WFAS_Calculations",year,request.Channel,request.Id,request.PackageHash,
                "upgrade",activeVersion,candidateVersion,loader,active,package.Core);
            string releaseRoot=Dispatch.Root(year);Ordinary(releaseRoot);Directory.CreateDirectory(releaseRoot);
            string targetDir=Path.Combine(releaseRoot,request.Id);if(Directory.Exists(targetDir))throw new IOException("Папка кандидата уже существует.");
            Directory.CreateDirectory(targetDir);Ordinary(targetDir);
            string target=Path.Combine(targetDir,"WFAS.Calculations.Core."+request.Version+".dll");
            using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {output.Write(package.Core,0,package.Core.Length);output.Flush(true);}
            string ready=Path.Combine(targetDir,"ready.txt");
            File.WriteAllText(ready,"WFAS-CALC-HOT-1\n"+request.Version+"\n"+request.CoreHash+"\n",Encoding.ASCII);
            if(HashFile(target)!=request.CoreHash)throw new InvalidDataException("SHA256 staged ядра не совпадает.");
            Dispatch.Activate(target,year);
            WriteStatus(root,request,"activated","Горячее ядро активировано в безопасном Idling. Предыдущая версия сохранена для отката.");
        }
        internal static void OnIdle(object sender,IdlingEventArgs e)
        {
            if(WFAS.Update.Revit.VersionedPort.Active||Interlocked.CompareExchange(ref running,1,0)!=0)return;
            try
            {
                var ui=sender as UIApplication;if(ui==null)return;
                string year=ui.Application.VersionNumber;
                if(year!="2024"&&year!="2025"&&year!="2026"&&year!="2027")return;
                string root=Root(year),pending=Path.Combine(root,"pending.txt");
                Ordinary(root);
                if(!File.Exists(pending))return;
                string lockPath=Path.Combine(root,"publish.lock");
                FileStream lease;
                try{lease=new FileStream(lockPath,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
                catch(IOException){return;}
                using(lease)
                {
                    if(!SafeIdle(ui))return;
                    Request request=Parse(ReadBounded(pending,512));
                    string status=Path.Combine(root,"status_"+request.Id+".txt");
                    if(File.Exists(status))return;
                    try{Process(root,year,request);}
                    catch(Exception ex)
                    {
                        Trace.WriteLine("WFAS_Calculations Hot Update Simple: "+ex);
                        try{WriteStatus(root,request,"failed",ex.GetType().Name+": "+ex.Message);}catch(Exception write){Trace.WriteLine(write);}
                    }
                }
            }
            catch(Exception ex){Trace.WriteLine("WFAS_Calculations Hot Update Simple: "+ex);}
            finally{Interlocked.Exchange(ref running,0);}
        }
    }
}