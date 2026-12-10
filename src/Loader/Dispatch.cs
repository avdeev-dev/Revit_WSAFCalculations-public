using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.Attributes;
using WF = System.Windows.Forms;
namespace WFAS.Calculations {
 internal static class Dispatch {
  internal static readonly string[] Names={"CalcBasicCommand","CalcModelCommand","CheckCommand","NetworkCommand","DemandCommand","SmartCommand"};
  static readonly Dictionary<string,Assembly> Loaded=new Dictionary<string,Assembly>(StringComparer.OrdinalIgnoreCase);
  internal static string Active, Previous;
  internal static string Root(string year) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WFAS_Calculations","releases",year);
  internal static string Initial => Path.Combine(Path.GetDirectoryName(typeof(Dispatch).Assembly.Location),"WFAS.Calculations.Core.dll");
  static bool IsChild(string path,string root) {
   string r=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)+Path.DirectorySeparatorChar;
   string p=Path.GetFullPath(path);
   return p.StartsWith(r,StringComparison.OrdinalIgnoreCase);
  }
  static void Ordinary(string path) {
   for(string p=Path.GetFullPath(path);!string.IsNullOrEmpty(p);p=Path.GetDirectoryName(p))
    if((File.Exists(p)||Directory.Exists(p))&&(File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)
     throw new InvalidDataException("Путь содержит ссылку или точку повторного анализа.");
  }
  static string Hash(string path) {
   Ordinary(path);
   using(var input=File.OpenRead(path))
   using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","");
  }
  static void VerifyReady(string path,string year) {
   string dir=Path.GetDirectoryName(path),ready=Path.Combine(dir,"ready.txt");
   Ordinary(path);Ordinary(ready);
   if(!File.Exists(path)||!File.Exists(ready))throw new InvalidDataException("Не найдено подтверждение версии ядра.");
   var rows=File.ReadAllLines(ready,Encoding.ASCII);
   if(rows.Length!=3||rows[0]!="WFAS-CALC-HOT-1")throw new InvalidDataException("Некорректное подтверждение версии ядра.");
   Version version;
   if(!Version.TryParse(rows[1],out version)||version.Revision!=-1||version.Build<0||version.ToString(3)!=rows[1]||
      AssemblyName.GetAssemblyName(path).Version!=new Version(rows[1]+".0")||Hash(path)!=rows[2])
    throw new InvalidDataException("Контрольная сумма или версия ядра не совпадает.");
  }
  static string PointerValue(string path,string year) {
   string initial=Path.GetFullPath(Initial);
   if(Path.GetFullPath(path).Equals(initial,StringComparison.OrdinalIgnoreCase))return "@installed";
   string root=Path.GetFullPath(Root(year)).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)+Path.DirectorySeparatorChar;
   string full=Path.GetFullPath(path);
   if(!full.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Активное ядро находится вне хранилища WFAS_Calculations.");
   return full.Substring(root.Length).Replace(Path.DirectorySeparatorChar,'/');
  }
  static string ResolvePointer(string value,string year) {
   if(value=="@installed")return Path.GetFullPath(Initial);
   if(string.IsNullOrWhiteSpace(value)||value.Length>400||value.Contains("..")||Path.IsPathRooted(value))
    throw new InvalidDataException("Некорректный указатель версии.");
   string root=Path.GetFullPath(Root(year)).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)+Path.DirectorySeparatorChar;
   string path=Path.GetFullPath(Path.Combine(root,value.Replace('/',Path.DirectorySeparatorChar)));
   if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Указатель версии выходит за пределы хранилища.");
   VerifyReady(path,year);
   return path;
  }
  static void Persist(string year,string active,string previous) {
   string root=Root(year);Directory.CreateDirectory(root);Ordinary(root);
   string state=Path.Combine(root,"state.txt"),temp=state+"."+Guid.NewGuid().ToString("N")+".tmp";
   string value="WFAS-CALC-STATE-1\n"+PointerValue(active,year)+"\n"+(previous==null?"-":PointerValue(previous,year))+"\n";
   try {
    using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
     var bytes=Encoding.ASCII.GetBytes(value);f.Write(bytes,0,bytes.Length);f.Flush(true);
    }
    if(File.Exists(state))File.Replace(temp,state,null);else File.Move(temp,state);
   } finally {if(File.Exists(temp))File.Delete(temp);}
  }
  internal static void Initialize(string year) {
   Active=Path.GetFullPath(Initial);Previous=null;
   string root=Root(year),state=Path.Combine(root,"state.txt");
   try {
    Ordinary(root);
    if(!File.Exists(state))return;
    Ordinary(state);
    var rows=File.ReadAllLines(state,Encoding.ASCII);
    if(rows.Length!=3||rows[0]!="WFAS-CALC-STATE-1"||rows[2].Length==0)
     throw new InvalidDataException("Некорректное состояние версий.");
    string active=ResolvePointer(rows[1],year);
    string previous=rows[2]=="-"?null:ResolvePointer(rows[2],year);
    if(!active.Equals(Path.GetFullPath(Initial),StringComparison.OrdinalIgnoreCase))Validate(active,year);
    if(previous!=null&&!previous.Equals(Path.GetFullPath(Initial),StringComparison.OrdinalIgnoreCase)) {
     try{Validate(previous,year);}catch(Exception ex){System.Diagnostics.Trace.WriteLine("WFAS_Calculations: предыдущая версия не принята для отката. "+ex);previous=null;}
    }
    Active=active;Previous=previous;
   } catch(Exception ex) {
    Active=Path.GetFullPath(Initial);Previous=null;
    System.Diagnostics.Trace.WriteLine("WFAS_Calculations: сохранённое состояние версий не принято; используется установленное ядро. "+ex);
   }
  }
  internal static Assembly Validate(string path,string year) {
   path=Path.GetFullPath(path);Ordinary(path);
   if(!File.Exists(path))throw new FileNotFoundException("Файл ядра не найден.",path);
   if(!path.Equals(Path.GetFullPath(Initial),StringComparison.OrdinalIgnoreCase))VerifyReady(path,year);
   if(!Loaded.TryGetValue(path,out var a)) {
    if(Loaded.Count>=12) throw new InvalidOperationException("Лимит загруженных сборок: требуется плановый перезапуск Revit.");
    var name=AssemblyName.GetAssemblyName(path);
    if(!name.Name.StartsWith("WFAS.Calculations.Core",StringComparison.Ordinal)) throw new InvalidOperationException("Неверное имя ядра.");
    if(Loaded.Values.Any(x=>x.FullName==name.FullName)) throw new InvalidOperationException("Повторный идентификатор сборки.");
    a=Assembly.Load(File.ReadAllBytes(path)); Loaded.Add(path,a);
   }
   if(!a.GetCustomAttributes<AssemblyMetadataAttribute>().Any(x=>x.Key=="RevitVersion" && x.Value==year)) throw new InvalidOperationException("Несовместимая версия Revit.");
   foreach(var n in Names) { var t=a.GetType("WFAS.Calculations."+n,true); if(!typeof(IExternalCommand).IsAssignableFrom(t)||t.IsAbstract||t.GetConstructor(Type.EmptyTypes)==null) throw new InvalidOperationException(n); }
   return a;
  }
  internal static void Activate(string path,string year) {
   path=Path.GetFullPath(path);
   string initial=Path.GetFullPath(Initial);
   if(!path.Equals(initial,StringComparison.OrdinalIgnoreCase)) {
    if(!IsChild(path,Root(year)))throw new InvalidDataException("Ядро должно находиться в локальном хранилище WFAS_Calculations.");
    VerifyReady(path,year);
   }
   Validate(path,year);
   string oldActive=Active??initial,oldPrevious=Previous;
   if(oldActive.Equals(path,StringComparison.OrdinalIgnoreCase))return;
   Active=path;Previous=oldActive;
   try{Persist(year,Active,Previous);}
   catch{Active=oldActive;Previous=oldPrevious;throw;}
  }
  internal static Result Run(string name,ExternalCommandData data,ref string message,ElementSet elements){if(WFAS.Update.Revit.VersionedPort.Active)return WFAS.Update.Revit.VersionedPort.Run("WFAS.Calculations."+name,data,ref message,elements);try{var a=Validate(Active??Initial,data.Application.Application.VersionNumber); var cmd=(IExternalCommand)Activator.CreateInstance(a.GetType("WFAS.Calculations."+name,true));return cmd.Execute(data,ref message,elements);}catch(Exception ex){message=ex.ToString();return Result.Failed;}}
 }
 [Transaction(TransactionMode.ReadOnly)] public sealed class VersionCommand:IExternalCommand {
  public Result Execute(ExternalCommandData data,ref string message,ElementSet elements){if(WFAS.Update.Revit.VersionedPort.Active)return WFAS.Update.Revit.VersionedPort.Show();try{
   string year=data.Application.Application.VersionNumber;
   if(WFAS.HotUpdate.PublicReleaseCatalog.LocalChannel(WFAS.HotUpdate.PublicProduct.Calculations,year)!=WFAS.HotUpdate.ReleaseChannel.Alpha) { TaskDialog.Show("ВКиПТ Расчеты","Локальная активация доступна только в режиме разработчика."); return Result.Cancelled; }
   string root=Dispatch.Root(year); Directory.CreateDirectory(root);
   using(var f=new WF.Form{Text="ВКиПТ Расчеты — версии ядра",Width=780,Height=420,StartPosition=WF.FormStartPosition.CenterScreen,AutoScaleMode=WF.AutoScaleMode.Dpi}){
    var list=new WF.ListBox{Dock=WF.DockStyle.Fill,HorizontalScrollbar=true}; var status=new WF.Label{Dock=WF.DockStyle.Top,Height=65,Text="Активная сборка: "+(Dispatch.Active??Dispatch.Initial)};
    var bar=new WF.FlowLayoutPanel{Dock=WF.DockStyle.Bottom,Height=55}; var activate=new WF.Button{Text="Активировать",AutoSize=true}; var rollback=new WF.Button{Text="Откатить",AutoSize=true}; var close=new WF.Button{Text="Закрыть",AutoSize=true};
    list.Items.Add(Dispatch.Initial); foreach(var dir in Directory.GetDirectories(root).OrderByDescending(x=>x)) if(File.Exists(Path.Combine(dir,"ready.txt"))) foreach(var dll in Directory.GetFiles(dir,"WFAS.Calculations.Core*.dll")) list.Items.Add(dll);
    Action<string> change=path=>{try{Dispatch.Activate(path,year);status.Text="Активная сборка: "+Dispatch.Active;}catch(Exception ex){WF.MessageBox.Show(ex.Message,"Ошибка активации");}};
    activate.Click+=(s,e)=>{if(list.SelectedItem is string path)change(path);}; rollback.Click+=(s,e)=>{if(Dispatch.Previous!=null)change(Dispatch.Previous);};close.Click+=(s,e)=>f.Close();bar.Controls.AddRange(new WF.Control[]{activate,rollback,close});f.Controls.Add(list);f.Controls.Add(status);f.Controls.Add(bar);f.ShowDialog();
   }return Result.Succeeded;
  }catch(Exception ex){message=ex.ToString();return Result.Failed;}}
 }
[Transaction(TransactionMode.ReadOnly)] public sealed class BasicProxy:IExternalCommand { public Result Execute(ExternalCommandData d,ref string m,ElementSet e)=>Dispatch.Run("CalcBasicCommand",d,ref m,e); }
[Transaction(TransactionMode.ReadOnly)] public sealed class ModelProxy:IExternalCommand { public Result Execute(ExternalCommandData d,ref string m,ElementSet e)=>Dispatch.Run("CalcModelCommand",d,ref m,e); }
[Transaction(TransactionMode.ReadOnly)] public sealed class CheckProxy:IExternalCommand { public Result Execute(ExternalCommandData d,ref string m,ElementSet e)=>Dispatch.Run("CheckCommand",d,ref m,e); }
[Transaction(TransactionMode.ReadOnly)] public sealed class NetworkProxy:IExternalCommand { public Result Execute(ExternalCommandData d,ref string m,ElementSet e)=>Dispatch.Run("NetworkCommand",d,ref m,e); }
[Transaction(TransactionMode.ReadOnly)] public sealed class DemandProxy:IExternalCommand { public Result Execute(ExternalCommandData d,ref string m,ElementSet e)=>Dispatch.Run("DemandCommand",d,ref m,e); }
[Transaction(TransactionMode.ReadOnly)] public sealed class SmartProxy:IExternalCommand { public Result Execute(ExternalCommandData d,ref string m,ElementSet e)=>Dispatch.Run("SmartCommand",d,ref m,e); }
}