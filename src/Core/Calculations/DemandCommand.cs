using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using WFAS.Calculations.Ui;
using TextBox=System.Windows.Controls.TextBox;
using ComboBox=System.Windows.Controls.ComboBox;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using WFAS.Calculations.Norms;
namespace WFAS.Calculations {
 [Transaction(TransactionMode.ReadOnly)] public sealed class DemandCommand:IExternalCommand {
 public Result Execute(ExternalCommandData data,ref string message,ElementSet elements){try{
 var f=new FluentDialog(data.Application.MainWindowHandle,"Расходы СП 30 — "+CalcUi.Version,760,650,560,420);
 var root=new DockPanel{LastChildFill=true};var close=CalcUi.Close(f);close.HorizontalAlignment=HorizontalAlignment.Right;DockPanel.SetDock(close,Dock.Bottom);root.Children.Add(close);
 var panel=new StackPanel();root.Children.Add(f.Scroll(panel));
 panel.Children.Add(f.Panel(f.Text("Однородная группа. q0, q0hr и qhrU вводятся по А.2.\r\nМаксимальный расход прибора — по А.1. Для стоков вводится отдельно.",12,f.Muted)));
 string[] names={"N — число приборов","U — число потребителей","q0, л/с","qhrU, л/ч на потребителя","q0hr, л/ч","Макс. секундный расход прибора, л/с","Макс. сброс прибора, л/с","L по примечанию 5.1, м"};
 var fields=names.Select(n=>{panel.Children.Add(f.Text(n));var x=CalcUi.Edit(f,"",240);x.HorizontalAlignment=HorizontalAlignment.Left;panel.Children.Add(x);return x;}).ToArray();
 var run=f.MakeButton("Рассчитать",true);run.IsDefault=true;panel.Children.Add(run);var result=f.Text("");panel.Children.Add(f.Panel(result));foreach(var x in fields)x.TextChanged+=(s,e)=>result.Text="";
 run.Click+=(s,e)=>{try{result.Text="";int n=int.Parse(fields[0].Text),u=int.Parse(fields[1].Text);double q=double.Parse(fields[2].Text),qu=double.Parse(fields[3].Text),qh=double.Parse(fields[4].Text),max=double.Parse(fields[5].Text);if(n<1||u<1||new[]{q,qu,qh,max}.Any(x=>!(x>0)||double.IsInfinity(x)))throw new ArgumentException("Положительные конечные исходные данные обязательны");double p=Sp30.P(qu,u,q,n);double water=DemandNetwork.Water(n,p,q,max);result.Text=$"P = {p:G5}; Q = {water:F3} л/с";double hour=n==1?0:DemandNetwork.Hour(n,p,q,qh);if(n>1)result.Text+=$"\r\nQhr = {hour:F3} м³/ч";if(n==1)result.Text="P = "+p.ToString("G5")+"; Q = "+water.ToString("F3")+" л/с\r\nЧасовой расход одного прибора не рассчитывается";
 if(fields[6].Text.Trim().Length>0){double qs=double.Parse(fields[6].Text);if(!(qs>0)||double.IsInfinity(qs))throw new ArgumentException("Сброс прибора");result.Text+=$"\r\nСтояк (только если введены общие расходы): {Sp30.QsRiser(water,qs):F3} л/с";if(fields[7].Text.Trim().Length>0){double l=double.Parse(fields[7].Text);if(!(l>=1&&l<=1000)||n<4||n>1000)throw new ArgumentException("За пределами таблицы 5.1");result.Text+=$"\r\nГоризонтальный участок (общие расходы): {Sp30.QsL(hour,n,l,qs):F3} л/с";}}}catch(Exception ex){result.Text="Расчёт не выполнен: "+ex.Message;}};
 f.SetBody(root);f.ShowDialog();return Result.Succeeded;}catch(Exception ex){message=ex.Message;return Result.Failed;}}
 }
}
