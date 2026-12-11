using System;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Globalization;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using WFAS.Calculations.Ui;
using TextBox=System.Windows.Controls.TextBox;
using ComboBox=System.Windows.Controls.ComboBox;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Plumbing;
using Autodesk.Revit.UI;
using TaskDialog=Autodesk.Revit.UI.TaskDialog;
namespace WFAS.Calculations {
 internal static class PipeMaterial {
 internal static string Detect(Pipe p){var doc=p.Document; var t=doc.GetElement(p.GetTypeId()); var s=(p.Name+" "+t?.Name).ToLowerInvariant();
 var segment=p.get_Parameter(BuiltInParameter.RBS_PIPE_SEGMENT_PARAM); if(segment!=null&&segment.StorageType==StorageType.ElementId){var e=doc.GetElement(segment.AsElementId());s+=" "+e?.Name?.ToLowerInvariant();}
 if(s.Contains("sml")||s.Contains("смл"))return "SML";if(s.Contains("kml"))return "KML";if(s.Contains("bml"))return "BML";if(s.Contains("нержав"))return "Нержавеющая сталь";if(s.Contains("сталь")||s.Contains("steel"))return "Сталь";if(s.Contains("полипропилен")||s.Contains("pp-r"))return "PP";if(s.Contains("пвх")||s.Contains("pvc"))return "PVC";if(s.Contains("полиэтилен")||s.Contains("pe-hd"))return "PE";if(s.Contains("pex"))return "PEX";if(s.Contains("чугун"))return "Чугун";if(s.Contains("медь"))return "Медь";return "Не определён";}
 }
 internal sealed class SmartTable {
 internal sealed class Point {internal int D,Page;internal double I,H,Q,V;}
 internal readonly List<Point> Points=new List<Point>();
 internal SmartTable(){using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("WFAS.Calculations.Resources.smart.csv"))using(var reader=new StreamReader(stream)){reader.ReadLine();string line;while((line=reader.ReadLine())!=null){var a=line.Split(',');double[] n=a.Select(x=>double.Parse(x,CultureInfo.InvariantCulture)).ToArray();Points.Add(new Point{D=(int)n[0],I=n[1],H=n[2],Q=n[3],V=n[4],Page=(int)n[5]});}}}
 internal Point At(int d,double i,double h){var rows=Points.Where(x=>x.D==d&&Math.Abs(x.H-h)<1e-8).OrderBy(x=>x.I).ToArray();var exact=rows.FirstOrDefault(x=>Math.Abs(x.I-i)<1e-6);if(exact!=null)return exact;var a=rows.LastOrDefault(x=>x.I<i);var b=rows.FirstOrDefault(x=>x.I>i);if(a==null||b==null)return null; // no extrapolation; no bridging missing row at DN150
 if(d==150&&Math.Abs(h-.5)<1e-8&&a.Page==71&&b.Page==71)return null;
 double t=(i-a.I)/(b.I-a.I);return new Point{D=d,I=i,H=h,Q=a.Q+t*(b.Q-a.Q),V=a.V+t*(b.V-a.V),Page=a.Page};}
 }
 [Transaction(TransactionMode.ReadOnly)] public sealed class SmartCommand:IExternalCommand {
 public Result Execute(ExternalCommandData data,ref string message,ElementSet elements){try{var ui=data.Application.ActiveUIDocument;if(ui==null)return Result.Cancelled;var table=new SmartTable();var pipes=ui.Selection.GetElementIds().Select(x=>ui.Document.GetElement(x)).OfType<Pipe>().ToArray();
 {
 var f=new FluentDialog(data.Application.MainWindowHandle,"SMART SML — "+CalcUi.Version,900,680,680,480);
 var layout=CalcUi.Layout(2,0,0,0,0,0,0,1,0);
 var info=f.Text("Каталожный расчёт горизонтальной самотечной магистрали.\r\nSMART, 2026-10, PDF стр. 69–75. Подтвердите серию и направление уклона.",12,f.Muted);CalcUi.Put(layout,f.Panel(info),0,0,2);
 var dn=FluentTable.Combo(f,table.Points.Select(x=>x.D).Distinct().OrderBy(x=>x).ToArray());dn.SelectedItem=100;
 var slope=CalcUi.Edit(f,"10");var fill=FluentTable.Combo(f,Enumerable.Range(1,16).Select(j=>j/20.0).ToArray());fill.SelectedItem=.5;var q=CalcUi.Edit(f,"0");
 FrameworkElement[] inputs={dn,slope,fill,q};string[] names={"D по каталогу, мм","Уклон, мм/м","Предельное h/d (задаёт инженер)","Расход, л/с (0 — не задан)"};
 for(int j=0;j<4;j++){CalcUi.Put(layout,f.Text(names[j]),j+1);CalcUi.Put(layout,inputs[j],j+1,1);}
 if(pipes.Length==1){var p=pipes[0];var par=p.get_Parameter(BuiltInParameter.RBS_PIPE_DIAMETER_PARAM);if(par!=null){int d=(int)Math.Round(UnitUtils.ConvertFromInternalUnits(par.AsDouble(),UnitTypeId.Millimeters));if(dn.Items.Contains(d))dn.SelectedItem=d;}var line=(p.Location as LocationCurve)?.Curve as Line;if(line!=null){var delta=line.GetEndPoint(1)-line.GetEndPoint(0);var h=Math.Sqrt(delta.X*delta.X+delta.Y*delta.Y);if(h>1e-8){var i=Math.Abs(delta.Z)/h*1000;if(i<=1000)slope.Text=i.ToString("0.###",CultureInfo.CurrentCulture);}}info.Text+="\r\nТруба "+p.Id+"; материал (по названию): "+PipeMaterial.Detect(p)+". Проверьте D и уклон.";}
 var confirm=f.Check("Подтверждаю применимость таблицы SMART к этому участку",false);CalcUi.Put(layout,confirm,5,0,2);
 var output=CalcUi.Output(f);CalcUi.Put(layout,output,6,0,2);
 var run=f.MakeButton("Рассчитать",true);run.IsDefault=true;CalcUi.Put(layout,run,7);CalcUi.Put(layout,CalcUi.Close(f),7,1);
 run.Click+=(sender,e)=>{try{if(confirm.IsChecked!=true){output.Text="Подтвердите исходные данные.";return;}var d=(int)dn.SelectedItem;double i=CalcUi.Number(slope,0,1000,"уклон"),h=(double)fill.SelectedItem;double flow=CalcUi.Number(q,0,100000,"расход");var a=table.At(d,i,h);if(a==null){output.Text="Нет табличных данных для выбранных условий. Экстраполяция запрещена.";return;}output.Text=$"Пропускная способность: {a.Q:0.###} л/с\r\nСкорость при заданном наполнении: {a.V:0.###} м/с\r\n";if(flow>0){output.Text+=(flow<=a.Q?"Расход не превышает каталожную способность":"Расход превышает каталожную способность")+"\r\nПодходящие D при том же уклоне и h/d (только имеющиеся данные): "+string.Join(", ",table.Points.Select(x=>x.D).Distinct().OrderBy(x=>x).Where(x=>{var z=table.At(x,i,h);return z!=null&&z.Q>=flow;}));}output.Text+="\r\nМежду уклонами — линейная интерполяция. Это не проверка СП и не скорость при фактическом расходе.";}catch(Exception ex){output.Text="Расчёт не выполнен: "+ex.Message;}};
 f.SetBody(layout);f.ShowDialog();}return Result.Succeeded;}catch(Exception ex){message=ex.ToString();return Result.Failed;}}
 }
}
