using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Collections.ObjectModel;
using System.Data;
using WFAS.Calculations.Ui;
using MessageBox=System.Windows.MessageBox;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Plumbing;
using Autodesk.Revit.UI;
using WFAS.Calculations.Norms;
namespace WFAS.Calculations {
 [Transaction(TransactionMode.ReadOnly)] public sealed class NetworkCommand:IExternalCommand {
  static long Key(Element e)=>e.Id.Value;
  static bool CategoryIs(Element e,BuiltInCategory c)=>e.Category!=null&&e.Category.Id.Value==(long)c;
  static bool FixtureElement(Element e)=>CategoryIs(e,BuiltInCategory.OST_PlumbingFixtures);
  static bool Allowed(Element e)=>e is Pipe||CategoryIs(e,BuiltInCategory.OST_PipeFitting)||CategoryIs(e,BuiltInCategory.OST_PipeAccessory)||FixtureElement(e);
  static List<Connector> Ports(Element e){var pipe=e as Pipe;var fi=e as FamilyInstance;var cm=pipe!=null?pipe.ConnectorManager:fi?.MEPModel?.ConnectorManager;return cm==null?new List<Connector>():cm.Connectors.Cast<Connector>().Where(x=>x.Domain==Domain.DomainPiping&&x.ConnectorType==ConnectorType.End).ToList();}
  static string Candidate(Element e){var fi=e as FamilyInstance;string name=(fi?.Symbol?.FamilyName??"")+" "+e.Name;return new[]{"счетчик","счётчик","водомер","узел учета","узел учёта","water meter"}.Any(x=>name.IndexOf(x,StringComparison.OrdinalIgnoreCase)>=0)?"Кандидат: узел учёта":"";}
  public Result Execute(ExternalCommandData data,ref string message,ElementSet elements){try{
   var ui=data.Application.ActiveUIDocument;if(ui==null)return Result.Cancelled;var doc=ui.Document;
   var root=ui.Selection.GetElementIds().Select(id=>doc.GetElement(id)).OfType<Pipe>().ToList();if(root.Count!=1||ui.Selection.GetElementIds().Count!=1){Autodesk.Revit.UI.TaskDialog.Show("ВКиПТ Расчеты","Выделите одну начальную трубу тупиковой сети с открытым входом.");return Result.Cancelled;}
   var graph=new Dictionary<long,HashSet<long>>();var nodes=new Dictionary<long,Element>();var queue=new List<Element>{root[0]};nodes.Add(Key(root[0]),root[0]);int rootOpen=0;var virtualEnds=new Dictionary<long,Connector>(); long nextVirtual=-1;
   var rootPorts=Ports(root[0]);if(rootPorts.Count!=2)throw new ArgumentException("Начальная труба должна иметь два коннектора");
   var connectedRoot=rootPorts.Where(x=>x.IsConnected).ToList();if(connectedRoot.Count!=1)throw new ArgumentException("Начальная труба должна иметь один открытый вход");
   var system=connectedRoot[0].PipeSystemType;
   if(system!=PipeSystemType.DomesticColdWater&&system!=PipeSystemType.DomesticHotWater&&system!=PipeSystemType.Sanitary)throw new ArgumentException("Поддерживаются ХВС, ГВС и бытовая канализация");
   for(int i=0;i<queue.Count;i++){
    if(queue.Count>20000)throw new ArgumentException("Сеть больше лимита 20000 элементов");var e=queue[i];long k=Key(e);var adj=new HashSet<long>();graph.Add(k,adj);
    var ports=Ports(e);if(FixtureElement(e))ports=ports.Where(x=>x.PipeSystemType==system).ToList();
    if(ports.Count==0||ports.Any(x=>x.PipeSystemType!=system))throw new ArgumentException("Неоднозначный тип коннектора: "+k);
    if(FixtureElement(e)&&ports.Count!=1)throw new ArgumentException("Прибор с несколькими портами данного типа: "+k);
    foreach(var port in ports){var refs=port.AllRefs.Cast<Connector>().Where(x=>x.Owner.Id!=e.Id&&x.Domain==Domain.DomainPiping&&x.ConnectorType==ConnectorType.End&&port.IsConnectedTo(x)).ToList();
     if(refs.Count==0){if(k==Key(root[0])){rootOpen++;continue;}if(FixtureElement(e)||port.IsConnected)throw new ArgumentException("Неоднозначный открытый коннектор: "+k); long vk=nextVirtual--; virtualEnds.Add(vk,port); adj.Add(vk); graph.Add(vk,new HashSet<long>{k}); continue;}
     if(refs.Count!=1)throw new ArgumentException("Неоднозначное соединение: "+k);
     var other=refs[0].Owner;if(!Allowed(other)||other.Document!=doc||refs[0].PipeSystemType!=system)throw new ArgumentException("Неподдерживаемый элемент или переход системы: "+other.Id);
     long b=Key(other);if(!adj.Add(b))throw new ArgumentException("Несколько соединений между элементами");if(!nodes.ContainsKey(b)){nodes.Add(b,other);queue.Add(other);}
    }
   }
   if(rootOpen!=1)throw new ArgumentException("Не найден единственный вход");var tree=DemandNetwork.Orient(graph,Key(root[0]));
   foreach(var k in tree.Order.Skip(1))if(!virtualEnds.ContainsKey(k)&&(graph[k].Count==1)!=FixtureElement(nodes[k]))throw new ArgumentException("Конец сети не является прибором или прибор не является концом: "+k);
   var fixtures=nodes.Values.Where(FixtureElement).ToList();if(fixtures.Count==0&&virtualEnds.Count==0)throw new ArgumentException("Нет приборов");
   bool drain=system==PipeSystemType.Sanitary;bool hot=system==PipeSystemType.DomesticHotWater;
   {
    var f=new FluentDialog(data.Application.MainWindowHandle,"ВКиПТ Расчеты — сеть "+CalcUi.Version,1200,820,760,560);
    var layout=CalcUi.Layout(1,0,1.1,1.3,0,2,0);
    var info=f.Text("СП 30, локальная редакция 1–5. "+system+". Однородная группа потребителей, постоянное P.\nПодтвердите тип каждого семейства по А.1. q0 и P — по А.2 и 5.4; ввод вручную.\nКанализация: только количество и максимальный сброс прибора, без расчётного расхода участков.",12,f.Muted);
    CalcUi.Put(layout,f.Panel(info),0);
    var map=new CalcGrid(f,new[]{"Семейство / тип","Количество","Тип по А.1"},false,true);
    map.ReadOnly(0);map.ReadOnly(1);map.Choice(f,2,"Тип по А.1",Sp30.Fixtures.Select(x=>x.Name).ToArray());
    var groups=fixtures.GroupBy(x=>x.GetTypeId().Value).ToList();
    foreach(var g in groups)map.Add(g.ToList(),doc.GetElement(g.First().GetTypeId())?.Name+" / "+g.First().Name,g.Count(),null);
    CalcUi.Put(layout,map.View,1);
    var virtualGrid=new CalcGrid(f,new[]{"Элемент / порт","Шаблон / назначение","N приборов","U потребителей","Макс. прибор, л/с","Z, м"},false,true);
    virtualGrid.ReadOnly(0);virtualGrid.ReadOnly(5);
    foreach(var kv in virtualEnds.OrderBy(x=>x.Value.Owner.Id.Value).ThenBy(x=>x.Value.Id)){
        var port=kv.Value;virtualGrid.Add(kv.Key,port.Owner.Id.Value+" / "+port.Id,Candidate(port.Owner),null,null,null,port.Origin.Z*0.3048);
    }
    var virtualPanel=CalcUi.Layout(1,0,1);
    var bulk=new WrapPanel();
    var templates=new Dictionary<string,ConsumerTemplate>(StringComparer.OrdinalIgnoreCase);
    var templateNames=new ObservableCollection<string>();var templateChoice=FluentTable.Combo(f,templateNames);templateChoice.Width=160;
    var saveTemplate=f.MakeButton("Шаблон из строки");var applyTemplate=f.MakeButton("На выбранные");var selectHeight=f.MakeButton("Выбрать по Z");var tolerance=CalcUi.Edit(f,"0.3",65);
    Action<Action> safe=action=>{try{if(!virtualGrid.Commit())throw new ArgumentException("Завершите редактирование таблицы");action();}catch(Exception ex){MessageBox.Show(f,ex.Message,"Нагрузки",MessageBoxButton.OK,MessageBoxImage.Warning);}};
    saveTemplate.Click+=(sender,args)=>safe(()=>{
        var r=virtualGrid.Current;if(r==null)throw new ArgumentException("Выберите строку с заполненной нагрузкой");
        var t=ConsumerTemplate.Parse(Convert.ToString(CalcGrid.Cell(r,1)),Convert.ToString(CalcGrid.Cell(r,2)),Convert.ToString(CalcGrid.Cell(r,3)),Convert.ToString(CalcGrid.Cell(r,4)));
        if(templates.ContainsKey(t.Name))throw new ArgumentException("Шаблон с таким именем уже существует");
        templates.Add(t.Name,t);templateNames.Add(t.Name);templateChoice.SelectedItem=t.Name;
    });
    applyTemplate.Click+=(sender,args)=>safe(()=>{
        if(templateChoice.SelectedItem==null)throw new ArgumentException("Выберите шаблон");
        var rows=virtualGrid.Selected;if(rows.Length==0)throw new ArgumentException("Выберите подключения");
        var t=templates[(string)templateChoice.SelectedItem];
        if(MessageBox.Show(f,"Заменить нагрузки в выбранных строках: "+rows.Length+"?","Подтверждение",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        foreach(var r in rows){CalcGrid.Set(r,1,t.Name);CalcGrid.Set(r,2,t.N);CalcGrid.Set(r,3,t.U);CalcGrid.Set(r,4,t.Max);}
    });
    selectHeight.Click+=(sender,args)=>safe(()=>{
        var r=virtualGrid.Current;if(r==null)throw new ArgumentException("Выберите опорное подключение");
        double z=Convert.ToDouble(CalcGrid.Cell(r,5));double tol=ConsumerTemplate.Number(tolerance.Text);
        var rows=virtualGrid.Rows.Where(x=>ConsumerTemplate.WithinHeight(Convert.ToDouble(CalcGrid.Cell(x,5)),z,tol)).ToArray();
        virtualGrid.ClearSelection();foreach(var x in rows)virtualGrid.Select(x);
    });
    bulk.Children.Add(saveTemplate);bulk.Children.Add(templateChoice);bulk.Children.Add(applyTemplate);bulk.Children.Add(f.Text("Допуск Z, м"));bulk.Children.Add(tolerance);bulk.Children.Add(selectHeight);
    CalcUi.Put(virtualPanel,bulk,0);CalcUi.Put(virtualPanel,virtualGrid.View,1);CalcUi.Put(layout,virtualPanel,2);
    var inputs=new WrapPanel();var q0=CalcUi.Edit(f,"",80);var prob=CalcUi.Edit(f,"",80);
    var confirm=f.Check("Подтверждаю полноту сети и исходные данные",false);var run=f.MakeButton("Рассчитать",true);
    inputs.Children.Add(f.Text("q0, л/с"));inputs.Children.Add(q0);inputs.Children.Add(f.Text("P"));inputs.Children.Add(prob);inputs.Children.Add(confirm);inputs.Children.Add(run);
    CalcUi.Put(layout,inputs,3);q0.IsEnabled=prob.IsEnabled=!drain;
    var output=new CalcGrid(f,new[]{"ID трубы","N","U виртуальные","Макс. прибор, л/с","Q расч., л/с","Статус"},true);CalcUi.Put(layout,output.View,4);
    Action invalidate=()=>output.Clear();
    map.Changed+=invalidate;virtualGrid.Changed+=invalidate;q0.TextChanged+=(sender,args)=>invalidate();prob.TextChanged+=(sender,args)=>invalidate();confirm.Checked+=(sender,args)=>invalidate();confirm.Unchecked+=(sender,args)=>invalidate();
    run.Click+=(s,a)=>{try{if(!map.Commit()||!virtualGrid.Commit())throw new ArgumentException("Завершите редактирование таблиц");output.Clear();if(confirm.IsChecked!=true)throw new ArgumentException("Подтвердите исходные данные");double q=0,p=0;if(!drain&&(!double.TryParse(q0.Text,out q)||!double.TryParse(prob.Text,out p)||!(q>0)||double.IsInfinity(q)||!(p>0&&p<=1)))throw new ArgumentException("Проверьте q0 и P");var loads=new Dictionary<long,double>();foreach(var row in map.Rows){var norm=Sp30.Fixtures.FirstOrDefault(x=>x.Name==(CalcGrid.Cell(row,2) as string));if(norm==null)throw new ArgumentException("Не классифицирован прибор");double v=drain?norm.Q0s:hot?norm.Q0Hot:norm.Q0Cold;foreach(var e in (List<Element>)CalcGrid.Identity(row))loads.Add(Key(e),v);}var virtualLoads=new Dictionary<long,DemandNetwork.Load>();foreach(var row in virtualGrid.Rows){var t=ConsumerTemplate.Parse(Convert.ToString(CalcGrid.Cell(row,1)),Convert.ToString(CalcGrid.Cell(row,2)),Convert.ToString(CalcGrid.Cell(row,3)),Convert.ToString(CalcGrid.Cell(row,4)));virtualLoads.Add((long)CalcGrid.Identity(row),new DemandNetwork.Load{N=t.N,U=t.U,Max=t.Max});}var sums=DemandNetwork.AggregateMixed(tree,loads,virtualLoads);foreach(var k in tree.Order.Where(k=>nodes.ContainsKey(k)&&nodes[k] is Pipe)){var l=sums[k];string result="—",status="Требуется методика 5.5/5.7";if(!drain){try{result=DemandNetwork.Water(l.N,p,q,l.Max).ToString("0.###");status="Предварительно";}catch(ArgumentException ex){status=ex.Message;}}output.Add(nodes[k].Id,k,l.N,l.U,l.Max.ToString("0.###"),result,status);}}catch(Exception ex){output.Clear();MessageBox.Show(f,ex.Message,"Расчёт",MessageBoxButton.OK,MessageBoxImage.Warning);}};
    ElementId[] selected=null;var buttons=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
    var select=f.MakeButton("Выделить трубы");select.Click+=(sender,args)=>{selected=output.Selected.Select(r=>(ElementId)CalcGrid.Identity(r)).ToArray();if(selected.Length>0)f.Close();};
    buttons.Children.Add(select);buttons.Children.Add(CalcUi.Close(f));CalcUi.Put(layout,buttons,5);
    f.SetBody(layout);f.ShowDialog();if(selected!=null&&selected.Length>0)ui.Selection.SetElementIds(selected);
   }return Result.Succeeded;
  }catch(Exception ex){message=ex.Message;return Result.Failed;}}
 }
}
