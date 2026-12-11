using System;
using System.Linq;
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
 [Transaction(TransactionMode.ReadOnly)] public sealed class CheckCommand:IExternalCommand {
  static double? Read(Element e,BuiltInParameter key,ForgeTypeId unit){var p=e.get_Parameter(key);if(p==null||!p.HasValue||p.StorageType!=StorageType.Double)return null;var v=UnitUtils.ConvertFromInternalUnits(p.AsDouble(),unit);return double.IsNaN(v)||double.IsInfinity(v)?(double?)null:v;}
  static string F(double? x)=>x.HasValue?x.Value.ToString("0.###"):"—";
  sealed class Row {public ElementId Id;public string System;public double? D,Q,Slope;}
  public Result Execute(ExternalCommandData data,ref string message,ElementSet elements){try{
   var ui=data.Application.ActiveUIDocument;if(ui==null)return Result.Cancelled;var doc=ui.Document;
   var pipes=ui.Selection.GetElementIds().Select(id=>doc.GetElement(id)).OfType<Pipe>().ToList();if(pipes.Count==0){TaskDialog.Show("ВКиПТ Расчеты","Выделите трубы одного назначения в основном файле.");return Result.Cancelled;}
   var rows=new List<Row>();foreach(var p in pipes){var type=p.get_Parameter(BuiltInParameter.RBS_PIPING_SYSTEM_TYPE_PARAM);var name=type!=null&&type.StorageType==StorageType.ElementId?doc.GetElement(type.AsElementId())?.Name:null;double? slope=null;var line=(p.Location as LocationCurve)?.Curve as Line;if(line!=null){var d=line.GetEndPoint(1)-line.GetEndPoint(0);var h=Math.Sqrt(d.X*d.X+d.Y*d.Y);if(h>1e-8)slope=Math.Abs(d.Z)/h*1000;}rows.Add(new Row{Id=p.Id,System=name??"Не определена",D=Read(p,BuiltInParameter.RBS_PIPE_INNER_DIAM_PARAM,UnitTypeId.Millimeters),Q=Read(p,BuiltInParameter.RBS_PIPE_FLOW_PARAM,UnitTypeId.LitersPerSecond),Slope=slope});}
   ElementId[] selected=null;
   {
    var f=new FluentDialog(data.Application.MainWindowHandle,"ВКиПТ Расчеты — проверка труб "+CalcUi.Version,1150,650,650,420);
    var layout=CalcUi.Layout(1,0,0,0,1,0);
    var info=f.Text("Выберите критерий только для однородной выборки. СП 30, изм. 1–5 (локальная база).\r\nСкорость: расход модели должен быть подтверждён. Уклон: без направления потока; вертикали не проверяются.",12,f.Muted);CalcUi.Put(layout,f.Panel(info),0);
    var combo=FluentTable.Combo(f,new[]{"Не применять норматив","8.26а: общественные, шум >40 дБ","8.26а: административно-бытовые, шум >40 дБ","8.26а: производственные, шум >40 дБ","21.7: подвесные самотечные водостоки","19.1: нерасчётный участок 1/d (исключение)"});CalcUi.Put(layout,combo,1);
    var confirm=f.Check("Подтверждаю применимость критерия ко всем выбранным трубам и исходные данные",false);CalcUi.Put(layout,confirm,2);
    var grid=new CalcGrid(f,new[]{"ID","Тип системы","Dвн мм","Q модели л/с","|i| мм/м","V м/с","Предел (м/с или мм/м)","Результат"},true);CalcUi.Put(layout,grid.View,3);
    Action refresh=()=>{grid.Clear();var mode=confirm.IsChecked==true?(CheckMode)combo.SelectedIndex:CheckMode.None;foreach(var r in rows){double? v=PipeChecks.Valid(r.D)&&r.Q.HasValue&&Math.Abs(r.Q.Value)>0?(double?)Calc.Velocity(Math.Abs(r.Q.Value),r.D.Value):null;var lim=PipeChecks.Limit(mode,r.D);var actual=(int)mode<=3?v:r.Slope;var status=PipeChecks.Evaluate(mode,actual,lim);grid.Add(r.Id,r.Id.ToString(),r.System,F(r.D),F(r.Q),F(r.Slope),F(v),F(lim),status);}grid.ClearSelection();};
    combo.SelectionChanged+=(s,e)=>{confirm.IsChecked=false;refresh();};confirm.Checked+=(s,e)=>refresh();confirm.Unchecked+=(s,e)=>refresh();combo.SelectedIndex=0;
    var buttons=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
    var select=f.MakeButton("Выделить выбранные в Revit",true);select.Click+=(s,e)=>{selected=grid.Selected.Select(r=>(ElementId)CalcGrid.Identity(r)).ToArray();if(selected.Length>0)f.Close();};buttons.Children.Add(select);buttons.Children.Add(CalcUi.Close(f));CalcUi.Put(layout,buttons,4);f.SetBody(layout);f.ShowDialog();}
   if(selected!=null&&selected.Length>0)ui.Selection.SetElementIds(selected);return Result.Succeeded;
  }catch(Exception ex){message=ex.Message;return Result.Failed;}}
 }
}
