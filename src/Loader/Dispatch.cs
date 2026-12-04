using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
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
  internal static Assembly Validate(string path,string year) {
   path=Path.GetFullPath(path);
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
  internal static void Activate(string path,string year){Validate(path,year); if(Active!=path){Previous=Active??Initial;Active=path;}}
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
    list.Items.Add(Dispatch.Initial); foreach(var dir in Directory.GetDirectories(root).OrderByDescending(x=>x)) if(File.Exists(Path.Combine(dir,"ready.txt"))) foreach(var dll in Directory.GetFiles(dir,"WFAS.Calculations.Core.*.dll")) list.Items.Add(dll);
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