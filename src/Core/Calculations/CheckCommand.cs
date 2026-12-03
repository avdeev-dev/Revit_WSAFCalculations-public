using System;
using System.Linq;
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
 [Transaction(TransactionMode.ReadOnly)] public sealed class CheckCommand:IExternalCommand {
  static double? Read(Element e,BuiltInParameter key,ForgeTypeId unit){var p=e.get_Parameter(key);if(p==null||!p.HasValue||p.StorageType!=StorageType.Double)return null;var v=UnitUtils.ConvertFromInternalUnits(p.AsDouble(),unit);return double.IsNaN(v)||double.IsInfinity(v)?(double?)null:v;}
  static string F(double? x)=>x.HasValue?x.Value.ToString("0.###"):"—";
  sealed class Row {public ElementId Id;public string System;public double? D,Q,Slope;}
  public Result Execute(ExternalCommandData data,ref string message,ElementSet elements){try{
   var ui=data.Application.ActiveUIDocument;if(ui==null)return Result.Cancelled;var doc=ui.Document;
   var pipes=ui.Selection.GetElementIds().Select(id=>doc.GetElement(id)).OfType<Pipe>().ToList();if(pipes.Count==0){TaskDialog.Show("ВКиПТ Расчеты","Выделите трубы одного назначения в основном файле.");return Result.Cancelled;}
   var rows=new List<Row>();foreach(var p in pipes){var type=p.get_Parameter(BuiltInParameter.RBS_PIPING_SYSTEM_TYPE_PARAM);var name=type!=null&&type.StorageType==StorageType.ElementId?doc.GetElement(type.AsElementId())?.Name:null;double? slope=null;var line=(p.Location as LocationCurve)?.Curve as Line;if(line!=null){var d=line.GetEndPoint(1)-line.GetEndPoint(0);var h=Math.Sqrt(d.X*d.X+d.Y*d.Y);if(h>1e-8)slope=Math.Abs(d.Z)/h*1000;}rows.Add(new Row{Id=p.Id,System=name??"Не определена",D=Read(p,BuiltInParameter.RBS_PIPE_INNER_DIAM_PARAM,UnitTypeId.Millimeters),Q=Read(p,BuiltInParameter.RBS_PIPE_FLOW_PARAM,UnitTypeId.LitersPerSecond),Slope=slope});}
   ElementId[] selected=null;
   using(var f=new Form{Text="ВКиПТ Расчеты — проверка труб 0.6.6",Width=1150,Height=650,MinimumSize=new System.Drawing.Size(650,420),StartPosition=FormStartPosition.CenterParent,AutoScaleMode=AutoScaleMode.Dpi,ShowInTaskbar=false}){
    var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new System.Windows.Forms.Padding(10)};layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
    var info=new Label{AutoSize=true,Dock=DockStyle.Fill,Text="Выберите критерий только для однородной выборки. СП 30, изм. 1–5 (локальная база).\r\nСкорость: расход модели должен быть подтверждён. Уклон: без направления потока; вертикали не проверяются."};layout.Controls.Add(info,0,0);
    var combo=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList};combo.Items.AddRange(new object[]{"Не применять норматив","8.26а: общественные, шум >40 дБ","8.26а: административно-бытовые, шум >40 дБ","8.26а: производственные, шум >40 дБ","21.7: подвесные самотечные водостоки","19.1: нерасчётный участок 1/d (исключение)"});layout.Controls.Add(combo,0,1);
    var confirm=new System.Windows.Forms.CheckBox{AutoSize=true,Dock=DockStyle.Fill,Text="Подтверждаю применимость критерия ко всем выбранным трубам и исходные данные"};layout.Controls.Add(confirm,0,2);
    var grid=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=true,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.DisplayedCells};foreach(var n in new[]{"ID","Тип системы","Dвн мм","Q модели л/с","|i| мм/м","V м/с","Предел (м/с или мм/м)","Результат"})grid.Columns.Add(n,n);layout.Controls.Add(grid,0,3);
    Action refresh=()=>{grid.Rows.Clear();var mode=confirm.Checked?(CheckMode)combo.SelectedIndex:CheckMode.None;foreach(var r in rows){double? v=PipeChecks.Valid(r.D)&&r.Q.HasValue&&Math.Abs(r.Q.Value)>0?(double?)Calc.Velocity(Math.Abs(r.Q.Value),r.D.Value):null;var lim=PipeChecks.Limit(mode,r.D);var actual=(int)mode<=3?v:r.Slope;var status=PipeChecks.Evaluate(mode,actual,lim);int k=grid.Rows.Add(r.Id.ToString(),r.System,F(r.D),F(r.Q),F(r.Slope),F(v),F(lim),status);grid.Rows[k].Tag=r.Id;}grid.ClearSelection();};
    combo.SelectedIndexChanged+=(s,e)=>{confirm.Checked=false;refresh();};confirm.CheckedChanged+=(s,e)=>refresh();combo.SelectedIndex=0;
    var buttons=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill};var select=new Button{Text="Выделить выбранные в Revit",AutoSize=true};select.Click+=(s,e)=>{selected=grid.SelectedRows.Cast<DataGridViewRow>().Select(r=>(ElementId)r.Tag).ToArray();if(selected.Length>0)f.Close();};var close=new Button{Text="Закрыть",AutoSize=true,DialogResult=DialogResult.Cancel};buttons.Controls.Add(select);buttons.Controls.Add(close);layout.Controls.Add(buttons,0,4);f.CancelButton=close;f.Controls.Add(layout);FluentTheme.Apply(f);f.ShowDialog(new WindowWrapper(data.Application.MainWindowHandle));}
   if(selected!=null&&selected.Length>0)ui.Selection.SetElementIds(selected);return Result.Succeeded;
  }catch(Exception ex){message=ex.Message;return Result.Failed;}}
 }
}
