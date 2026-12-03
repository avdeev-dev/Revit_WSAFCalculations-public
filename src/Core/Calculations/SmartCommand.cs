using System;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Globalization;
using System.Collections.Generic;
using System.Windows.Forms;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Plumbing;
using Autodesk.Revit.UI;
using Form=System.Windows.Forms.Form;
using Label=System.Windows.Forms.Label;
using Button=System.Windows.Forms.Button;
using ComboBox=System.Windows.Forms.ComboBox;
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
 using(var f=new Form{Text="SMART SML — 0.6.6",Width=900,Height=680,MinimumSize=new System.Drawing.Size(680,520),AutoScaleMode=AutoScaleMode.Dpi,StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false,Font=new System.Drawing.Font("Segoe UI",11)}){
 var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=8,Padding=new System.Windows.Forms.Padding(16)};layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,45));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,55));for(int j=0;j<6;j++)layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
 var info=new Label{AutoSize=true,Text="Каталожный расчёт горизонтальной самотечной магистрали.\r\nSMART, 2026-10, PDF стр. 69–75. Подтвердите серию и направление уклона."};layout.Controls.Add(info,0,0);layout.SetColumnSpan(info,2);
 var dn=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList};foreach(var d in table.Points.Select(x=>x.D).Distinct().OrderBy(x=>x))dn.Items.Add(d);dn.SelectedItem=100;
 var slope=new NumericUpDown{Dock=DockStyle.Fill,DecimalPlaces=3,Minimum=0,Maximum=1000,Value=10};var fill=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList};for(int j=1;j<=16;j++)fill.Items.Add(j/20.0);fill.SelectedItem=.5;var q=new NumericUpDown{Dock=DockStyle.Fill,DecimalPlaces=3,Minimum=0,Maximum=100000};
 System.Windows.Forms.Control[] inputs={dn,slope,fill,q};string[] names={"D по каталогу, мм","Уклон, мм/м","Предельное h/d (задаёт инженер)","Расход, л/с (0 — не задан)"};for(int j=0;j<4;j++){layout.Controls.Add(new Label{Text=names[j],AutoSize=true},0,j+1);layout.Controls.Add(inputs[j],1,j+1);}
 if(pipes.Length==1){var p=pipes[0];var par=p.get_Parameter(BuiltInParameter.RBS_PIPE_DIAMETER_PARAM);if(par!=null){int d=(int)Math.Round(UnitUtils.ConvertFromInternalUnits(par.AsDouble(),UnitTypeId.Millimeters));if(dn.Items.Contains(d))dn.SelectedItem=d;}var line=(p.Location as LocationCurve)?.Curve as Line;if(line!=null){var delta=line.GetEndPoint(1)-line.GetEndPoint(0);var h=Math.Sqrt(delta.X*delta.X+delta.Y*delta.Y);if(h>1e-8){var i=Math.Abs(delta.Z)/h*1000;if(i<=1000)slope.Value=(decimal)i;}}info.Text+="\r\nТруба "+p.Id+"; материал (по названию): "+PipeMaterial.Detect(p)+". Проверьте D и уклон.";}
 var confirm=new System.Windows.Forms.CheckBox{AutoSize=true,Text="Подтверждаю применимость таблицы SMART к этому участку"};layout.Controls.Add(confirm,0,5);layout.SetColumnSpan(confirm,2);
 var output=new System.Windows.Forms.TextBox{Multiline=true,ReadOnly=true,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical};layout.Controls.Add(output,0,6);layout.SetColumnSpan(output,2);
 var run=new Button{Text="Рассчитать",AutoSize=true};var close=new Button{Text="Закрыть",AutoSize=true,DialogResult=DialogResult.Cancel};layout.Controls.Add(run,0,7);layout.Controls.Add(close,1,7);f.CancelButton=close;
 run.Click+=(s,e)=>{if(!confirm.Checked){output.Text="Подтвердите исходные данные.";return;}var d=(int)dn.SelectedItem;double i=(double)slope.Value,h=(double)fill.SelectedItem;var a=table.At(d,i,h);if(a==null){output.Text="Нет табличных данных для выбранных условий. Экстраполяция запрещена.";return;}output.Text=$"Пропускная способность: {a.Q:0.###} л/с\r\nСкорость при заданном наполнении: {a.V:0.###} м/с\r\n";if(q.Value>0){output.Text+=((double)q.Value<=a.Q?"Расход не превышает каталожную способность":"Расход превышает каталожную способность")+"\r\nПодходящие D при том же уклоне и h/d (только имеющиеся данные): "+string.Join(", ",table.Points.Select(x=>x.D).Distinct().OrderBy(x=>x).Where(x=>{var z=table.At(x,i,h);return z!=null&&z.Q>=(double)q.Value;}));}output.Text+="\r\nМежду уклонами — линейная интерполяция. Это не проверка СП и не скорость при фактическом расходе.";};
 f.Controls.Add(layout);FluentTheme.Apply(f);f.ShowDialog(new WindowWrapper(data.Application.MainWindowHandle));}return Result.Succeeded;}catch(Exception ex){message=ex.ToString();return Result.Failed;}}
 }
}
