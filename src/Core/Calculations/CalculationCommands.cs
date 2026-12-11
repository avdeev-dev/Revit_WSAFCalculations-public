using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using WFAS.Calculations.Ui;
using TextBox=System.Windows.Controls.TextBox;
using ComboBox=System.Windows.Controls.ComboBox;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Plumbing;
using Autodesk.Revit.UI;
using WFAS.Calculations;
using WFAS.Calculations.Norms;
using TaskDialog = Autodesk.Revit.UI.TaskDialog;
namespace WFAS.Calculations {
 [Transaction(TransactionMode.ReadOnly)]
 public class CalcModelCommand : IExternalCommand {
  static double? Read(Element e, BuiltInParameter key, ForgeTypeId unit) {
   var p=e.get_Parameter(key); if(p==null || !p.HasValue || p.StorageType!=StorageType.Double) return null;
   double v=UnitUtils.ConvertFromInternalUnits(p.AsDouble(),unit); return double.IsNaN(v)||double.IsInfinity(v)?(double?)null:v;
  }
  static string F(double? v) => v.HasValue?v.Value.ToString("0.###",CultureInfo.CurrentCulture):"—";
  public Result Execute(ExternalCommandData data, ref string message, ElementSet elements) {
   var ui=data.Application.ActiveUIDocument; if(ui==null)return Result.Cancelled;
   var doc=ui.Document; var ids=ui.Selection.GetElementIds(); var pipes=ids.Select(id=>doc.GetElement(id)).OfType<Pipe>().ToList();
   if(pipes.Count==0){TaskDialog.Show("Расчёты","Выделите трубы основной модели. Связи, фитинги и гибкие трубы пока не учитываются.");return Result.Cancelled;}
   {
    var form=new FluentDialog(data.Application.MainWindowHandle,"Расчёты по модели — "+CalcUi.Version,1150,650,650,420);
    var grid=new CalcGrid(form,new[]{"ID","Материал (предв.)","L, м","Dвн, мм","Dнар, мм","Объём, л","Масса*, кг","|ΔZ|, мм","|i|, мм/м","Поверхность, м²","Изоляция, м³","Q модели, л/с","V, м/с","Примечание"},true);
    double totalL=0,totalV=0,totalS=0,totalI=0; int nl=0,nv=0,ns=0,ni=0;
    foreach(var pipe in pipes){
     var l=Read(pipe,BuiltInParameter.CURVE_ELEM_LENGTH,UnitTypeId.Meters); var di=Read(pipe,BuiltInParameter.RBS_PIPE_INNER_DIAM_PARAM,UnitTypeId.Millimeters); var de=Read(pipe,BuiltInParameter.RBS_PIPE_OUTER_DIAMETER,UnitTypeId.Millimeters); var q=Read(pipe,BuiltInParameter.RBS_PIPE_FLOW_PARAM,UnitTypeId.LitersPerSecond);
     if(di<=0)di=null; if(de<=0)de=null; if(l<=0)l=null;
     double? vol=null,surf=null,ins=null,dz=null,slope=null,v=null;
     if(l.HasValue){totalL+=l.Value;nl++;if(di.HasValue){vol=Calc.Volume(di.Value,l.Value);totalV+=vol.Value;nv++;} if(de.HasValue){surf=PipeMetrics.Surface(de.Value,l.Value);totalS+=surf.Value;ns++;}}
     if(q.HasValue && q.Value!=0 && di.HasValue)v=Calc.Velocity(Math.Abs(q.Value),di.Value);
     var line=(pipe.Location as LocationCurve)?.Curve as Line;
     if(line!=null){var a=line.GetEndPoint(0);var b=line.GetEndPoint(1);var delta=b-a;dz=Math.Abs(U.ToMm(delta.Z));var sl=PipeMetrics.AbsoluteSlope(Math.Sqrt(delta.X*delta.X+delta.Y*delta.Y),delta.Z);if(sl.HasValue)slope=sl.Value*1000;}
     var insulation=InsulationLiningBase.GetInsulationIds(doc,pipe.Id);
     if(insulation.Count==0)ins=0;else if(insulation.Count==1 && l.HasValue && de.HasValue){var item=doc.GetElement(insulation.First()) as PipeInsulation;if(item!=null && item.Thickness>0)ins=PipeMetrics.Insulation(de.Value,U.ToMm(item.Thickness),l.Value);}
     if(ins.HasValue){totalI+=ins.Value;ni++;}
     var notes=new List<string>();if(!di.HasValue)notes.Add("Нет Dвн");if(!de.HasValue)notes.Add("Нет Dнар");if(!l.HasValue)notes.Add("Нет длины");if(!q.HasValue||q.Value==0)notes.Add("Расход не подтверждён");if(!slope.HasValue)notes.Add("Вертикаль / нет прямой оси");if(!ins.HasValue)notes.Add("Нет данных изоляции");
     grid.Add(pipe.Id,pipe.Id.ToString(),PipeMaterial.Detect(pipe),F(l),F(di),F(de),F(vol),F(vol),F(dz),F(slope),F(surf),F(ins),F(q),F(v),string.Join("; ",notes));
    }
    var header=form.Text($"Труб: {pipes.Count}; пропущено других элементов: {ids.Count-pipes.Count}. Длина: {F(totalL)} м ({nl}/{pipes.Count}).\r\nОбъём: {F(totalV)} л ({nv}/{pipes.Count}); поверхность: {F(totalS)} м² ({ns}/{pipes.Count}); изоляция: {F(totalI)} м³ ({ni}/{pipes.Count}).\r\n* Масса при 1000 кг/м³; только прямые участки без фитингов. Уклон без направления потока. Q — параметр модели, не нормативный расчёт.",12,form.Muted);
    var layout=CalcUi.Layout(1,0,1,0);
    CalcUi.Put(layout,form.Panel(header),0);CalcUi.Put(layout,grid.View,1);
    var close=CalcUi.Close(form);close.HorizontalAlignment=HorizontalAlignment.Right;CalcUi.Put(layout,close,2);
    form.SetBody(layout);form.ShowDialog();
   } return Result.Succeeded;
  }
 }
 [Transaction(TransactionMode.ReadOnly)]
 public class CalcBasicCommand : IExternalCommand {
  sealed class Item {public string Name;public string[] Labels;public string[] Defaults;public Func<double[],string> Run;public override string ToString()=>Name;}
  static string F(double v,string unit){if(double.IsNaN(v)||double.IsInfinity(v))throw new ArgumentException("Результат вне диапазона");return v.ToString("0.######")+" "+unit;}
  static Item I(string name,string labels,string defaults,Func<double[],string> run)=>new Item{Name=name,Labels=labels.Split('|'),Defaults=defaults.Split('|'),Run=run};
  public Result Execute(ExternalCommandData data,ref string message,ElementSet elements){
   var items=new[]{
    I("Скорость","Q, л/с|Dвн, мм","1|32",a=>F(Calc.Velocity(a[0],a[1]),"м/с")),
    I("Диаметр","Q, л/с|V, м/с","1|1",a=>F(Calc.Diameter(a[0],a[1]),"мм")),
    I("Объём","Dвн, мм|L, м","100|10",a=>F(Calc.Volume(a[0],a[1]),"л")),
    I("Уклон","Перепад, м|Горизонтальная длина, м","0.2|10",a=>F(Calc.Slope(a[0],a[1])*1000,"мм/м")),
    I("Перепад","Уклон, мм/м|Горизонтальная длина, м","20|10",a=>F(Calc.Drop(a[0]/1000,a[1]),"м")),
    I("Давление","Напор, м|Плотность, кг/м³","10|1000",a=>F(Calc.Pressure(a[0],a[1]),"кПа")),
    I("Напор","Давление, кПа|Плотность, кг/м³","100|1000",a=>F(Calc.Head(a[0],a[1]),"м")),
    I("Линейные потери","Коэффициент Дарси|L, м|Dвн, мм|V, м/с","0.03|10|32|1",a=>F(Calc.LinearLoss(a[0],a[1],a[2],a[3]),"м")),
    I("Местные потери","Коэффициент ζ|V, м/с","2|1",a=>F(Calc.LocalLoss(a[0],a[1]),"м")),
    I("Самотёк (Маннинг, справочно)","Dвн, мм|h/d|Уклон, мм/м|n","100|0.5|20|0.011",a=>{var g=Calc.Gravity(a[0],a[1],a[2]/1000,a[3]);return F(g[0],"м/с")+"; "+F(g[1],"л/с");}),
    I("Самотёк (Norms, полимер)","Dвн, мм|h/d|Уклон, мм/м","103.6|0.3|20",a=>{if(a[0]<=0||a[1]<=0||a[1]>=1||a[2]<=0)throw new ArgumentException("Проверьте диаметр, уклон и наполнение");var g=Sp30.Gravity(a[0]/1000,a[2]/1000,a[1]);string why;bool ok=Sp30.SelfCleaning(g.v,a[1],true,out why);return F(g.v,"м/с")+"; "+F(g.q,"л/с")+"\r\nУсловие самоочищения: "+(ok?"выполнено":why);}),
    I("Мощность насоса","Q, л/с|H, м|Плотность, кг/м³|КПД (0–1)","2|30|1000|0.7",a=>F(Calc.Pump(a[0],a[1],a[2],a[3]),"кВт")),
    I("Тепловое удлинение","α, 1/°C|L, м|ΔT, °C","0.00015|10|40",a=>F(Calc.Expansion(a[0],a[1],a[2]),"мм")),
    I("Нагрев воды","Q, л/с|Плотность, кг/м³|c, кДж/(кг·К)|ΔT, °C","1|1000|4.186|50",a=>F(Calc.Heating(a[0],a[1],a[2],a[3]),"кВт"))};
   {
    var f=new FluentDialog(data.Application.MainWindowHandle,"Инженерные калькуляторы — "+CalcUi.Version,680,550,500,420);
    var root=CalcUi.Layout(1,0,1,0);
    var panel=CalcUi.Layout(2,0,0,0,0,0,0);
    var combo=FluentTable.Combo(f,items);CalcUi.Put(panel,combo,0,0,2);
    var labels=new TextBlock[4];var boxes=new TextBox[4];
    for(int j=0;j<4;j++){labels[j]=f.Text("");boxes[j]=CalcUi.Edit(f);CalcUi.Put(panel,labels[j],j+1);CalcUi.Put(panel,boxes[j],j+1,1);}
    var run=f.MakeButton("Рассчитать",true);run.IsDefault=true;CalcUi.Put(panel,run,5,0,2);
    var output=CalcUi.Output(f);CalcUi.Put(root,f.Scroll(panel),0);CalcUi.Put(root,output,1);
    var close=CalcUi.Close(f);close.HorizontalAlignment=HorizontalAlignment.Right;CalcUi.Put(root,close,2);
    combo.SelectionChanged+=(s,e)=>{var it=(Item)combo.SelectedItem;if(it==null)return;for(int j=0;j<4;j++){bool show=j<it.Labels.Length;labels[j].Visibility=boxes[j].Visibility=show?System.Windows.Visibility.Visible:System.Windows.Visibility.Collapsed;if(show){labels[j].Text=it.Labels[j];boxes[j].Text=it.Defaults[j].Replace(".",CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator);}}output.Text="Справочный расчёт. "+Sp30.Edition;};
    run.Click+=(s,e)=>{try{var it=(Item)combo.SelectedItem;var a=new double[it.Labels.Length];for(int j=0;j<a.Length;j++){if(!double.TryParse(boxes[j].Text.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out a[j])||double.IsNaN(a[j])||double.IsInfinity(a[j]))throw new ArgumentException("Некорректное число: "+it.Labels[j]);}output.Text=it.Run(a);}catch(Exception ex){output.Text="Ошибка: "+ex.Message;}};
    f.SetBody(root);combo.SelectedIndex=0;f.ShowDialog();
   }return Result.Succeeded;
  }
 }
}
