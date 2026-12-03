using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Plumbing;
using Autodesk.Revit.UI;
using WFAS.Calculations.Norms;
using Form=System.Windows.Forms.Form;
using Label=System.Windows.Forms.Label;
using Button=System.Windows.Forms.Button;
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
   using(var f=new Form{Text="ВКиПТ Расчеты 0.6.3 — сеть",Width=1150,Height=740,MinimumSize=new System.Drawing.Size(700,500),StartPosition=FormStartPosition.CenterParent,AutoScaleMode=AutoScaleMode.Dpi,ShowInTaskbar=false}){
    var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,Padding=new System.Windows.Forms.Padding(10)};layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.Percent,25));layout.RowStyles.Add(new RowStyle(SizeType.Percent,25));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.Percent,55));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
    var info=new Label{AutoSize=true,Text="СП 30, локальная редакция 1–5. "+system+". Однородная группа потребителей, постоянное P.\nПодтвердите тип каждого семейства по А.1. q0 и P — по А.2 и 5.4; ввод вручную.\nКанализация: только количество и максимальный сброс прибора, без расчётного расхода участков."};layout.Controls.Add(info,0,0);
    var map=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};map.Columns.Add(new DataGridViewTextBoxColumn{Name="Family",HeaderText="Семейство / тип",ReadOnly=true});map.Columns.Add(new DataGridViewTextBoxColumn{Name="Count",HeaderText="Количество",ReadOnly=true});var choice=new DataGridViewComboBoxColumn{Name="Norm",HeaderText="Тип по А.1"};choice.Items.AddRange(Sp30.Fixtures.Select(x=>(object)x.Name).ToArray());map.Columns.Add(choice);var groups=fixtures.GroupBy(x=>x.GetTypeId().Value).ToList();foreach(var g in groups){int j=map.Rows.Add(doc.GetElement(g.First().GetTypeId())?.Name+" / "+g.First().Name,g.Count());map.Rows[j].Tag=g.ToList();}layout.Controls.Add(map,0,1);
    var virtualGrid=new DataGridView{Dock=DockStyle.Fill,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
    foreach(var name in new[]{"Элемент / порт","Шаблон / назначение","N приборов","U потребителей","Макс. прибор, л/с","Z, м"})virtualGrid.Columns.Add(name,name);
    virtualGrid.Columns[0].ReadOnly=true;virtualGrid.Columns[5].ReadOnly=true;virtualGrid.SelectionMode=DataGridViewSelectionMode.FullRowSelect;virtualGrid.MultiSelect=true;
    foreach(var kv in virtualEnds.OrderBy(x=>x.Value.Owner.Id.Value).ThenBy(x=>x.Value.Id)){var port=kv.Value; int j=virtualGrid.Rows.Add(port.Owner.Id.Value+" / "+port.Id, Candidate(port.Owner),null,null,null,port.Origin.Z*0.3048);virtualGrid.Rows[j].Tag=kv.Key;}
    var virtualPanel=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2};virtualPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));virtualPanel.RowStyles.Add(new RowStyle(SizeType.Percent,100));
    var bulk=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=true};
    var templates=new Dictionary<string,ConsumerTemplate>(StringComparer.OrdinalIgnoreCase);var templateChoice=new System.Windows.Forms.ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=150};
    var saveTemplate=new Button{Text="Шаблон из строки",AutoSize=true};var applyTemplate=new Button{Text="На выбранные",AutoSize=true};var selectHeight=new Button{Text="Выбрать по Z",AutoSize=true};var tolerance=new System.Windows.Forms.TextBox{Text="0.3",Width=55};
    Action<Action> safe=action=>{try{virtualGrid.EndEdit();action();}catch(Exception ex){System.Windows.Forms.MessageBox.Show(f,ex.Message,"Нагрузки");}};
    saveTemplate.Click+=(s,a)=>safe(()=>{var r=virtualGrid.CurrentRow;if(r==null)throw new ArgumentException("Выберите строку с заполненной нагрузкой");var t=ConsumerTemplate.Parse(Convert.ToString(r.Cells[1].Value),Convert.ToString(r.Cells[2].Value),Convert.ToString(r.Cells[3].Value),Convert.ToString(r.Cells[4].Value));if(templates.ContainsKey(t.Name))throw new ArgumentException("Шаблон с таким именем уже существует");templates.Add(t.Name,t);templateChoice.Items.Add(t.Name);templateChoice.SelectedItem=t.Name;});
    applyTemplate.Click+=(s,a)=>safe(()=>{if(templateChoice.SelectedItem==null)throw new ArgumentException("Выберите шаблон");var rows=virtualGrid.SelectedRows.Cast<DataGridViewRow>().ToArray();if(rows.Length==0)throw new ArgumentException("Выберите подключения");var t=templates[(string)templateChoice.SelectedItem];if(System.Windows.Forms.MessageBox.Show(f,"Заменить нагрузки в выбранных строках: "+rows.Length+"?","Подтверждение",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;foreach(var r in rows){r.Cells[1].Value=t.Name;r.Cells[2].Value=t.N;r.Cells[3].Value=t.U;r.Cells[4].Value=t.Max;} });
    selectHeight.Click+=(s,a)=>safe(()=>{var r=virtualGrid.CurrentRow;if(r==null)throw new ArgumentException("Выберите опорное подключение");double z=Convert.ToDouble(r.Cells[5].Value);double tol=ConsumerTemplate.Number(tolerance.Text);var rows=virtualGrid.Rows.Cast<DataGridViewRow>().Where(x=>ConsumerTemplate.WithinHeight(Convert.ToDouble(x.Cells[5].Value),z,tol)).ToArray();virtualGrid.ClearSelection();foreach(var x in rows)x.Selected=true;});
    bulk.Controls.Add(saveTemplate);bulk.Controls.Add(templateChoice);bulk.Controls.Add(applyTemplate);bulk.Controls.Add(new Label{Text="Допуск Z, м",AutoSize=true});bulk.Controls.Add(tolerance);bulk.Controls.Add(selectHeight);virtualPanel.Controls.Add(bulk,0,0);virtualPanel.Controls.Add(virtualGrid,0,1);layout.Controls.Add(virtualPanel,0,2);
    var inputs=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=true};var q0=new System.Windows.Forms.TextBox{Width=80};var prob=new System.Windows.Forms.TextBox{Width=80};var confirm=new System.Windows.Forms.CheckBox{AutoSize=true,Text="Подтверждаю полноту сети и исходные данные"};var run=new Button{Text="Рассчитать",AutoSize=true};inputs.Controls.Add(new Label{Text="q0, л/с",AutoSize=true});inputs.Controls.Add(q0);inputs.Controls.Add(new Label{Text="P",AutoSize=true});inputs.Controls.Add(prob);inputs.Controls.Add(confirm);inputs.Controls.Add(run);layout.Controls.Add(inputs,0,3);q0.Enabled=prob.Enabled=!drain;
    var output=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.DisplayedCells};foreach(var name in new[]{"ID трубы","N","U виртуальные","Макс. прибор, л/с","Q расч., л/с","Статус"})output.Columns.Add(name,name);layout.Controls.Add(output,0,4);
    Action invalidate=()=>output.Rows.Clear();map.CellValueChanged+=(s,a)=>invalidate();virtualGrid.CellValueChanged+=(s,a)=>invalidate();q0.TextChanged+=(s,a)=>invalidate();prob.TextChanged+=(s,a)=>invalidate();confirm.CheckedChanged+=(s,a)=>invalidate();
    run.Click+=(s,a)=>{try{map.EndEdit();virtualGrid.EndEdit();output.Rows.Clear();if(!confirm.Checked)throw new ArgumentException("Подтвердите исходные данные");double q=0,p=0;if(!drain&&(!double.TryParse(q0.Text,out q)||!double.TryParse(prob.Text,out p)||!(q>0)||double.IsInfinity(q)||!(p>0&&p<=1)))throw new ArgumentException("Проверьте q0 и P");var loads=new Dictionary<long,double>();foreach(DataGridViewRow row in map.Rows){var norm=Sp30.Fixtures.FirstOrDefault(x=>x.Name==(row.Cells[2].Value as string));if(norm==null)throw new ArgumentException("Не классифицирован прибор");double v=drain?norm.Q0s:hot?norm.Q0Hot:norm.Q0Cold;foreach(var e in (List<Element>)row.Tag)loads.Add(Key(e),v);}var virtualLoads=new Dictionary<long,DemandNetwork.Load>();foreach(DataGridViewRow row in virtualGrid.Rows){var t=ConsumerTemplate.Parse(Convert.ToString(row.Cells[1].Value),Convert.ToString(row.Cells[2].Value),Convert.ToString(row.Cells[3].Value),Convert.ToString(row.Cells[4].Value));virtualLoads.Add((long)row.Tag,new DemandNetwork.Load{N=t.N,U=t.U,Max=t.Max});}var sums=DemandNetwork.AggregateMixed(tree,loads,virtualLoads);foreach(var k in tree.Order.Where(k=>nodes.ContainsKey(k)&&nodes[k] is Pipe)){var l=sums[k];string result="—",status="Требуется методика 5.5/5.7";if(!drain){try{result=DemandNetwork.Water(l.N,p,q,l.Max).ToString("0.###");status="Предварительно";}catch(ArgumentException ex){status=ex.Message;}}int j=output.Rows.Add(k,l.N,l.U,l.Max.ToString("0.###"),result,status);output.Rows[j].Tag=nodes[k].Id;}}catch(Exception ex){output.Rows.Clear();System.Windows.Forms.MessageBox.Show(f,ex.Message,"Расчёт");}};
    ElementId[] selected=null;var buttons=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill};var select=new Button{Text="Выделить трубы",AutoSize=true};select.Click+=(s,a)=>{selected=output.SelectedRows.Cast<DataGridViewRow>().Select(r=>(ElementId)r.Tag).ToArray();if(selected.Length>0)f.Close();};buttons.Controls.Add(select);var close=new Button{Text="Закрыть",AutoSize=true,DialogResult=DialogResult.Cancel};buttons.Controls.Add(close);layout.Controls.Add(buttons,0,5);f.CancelButton=close;f.Controls.Add(layout);FluentTheme.Apply(f);f.ShowDialog(new WindowWrapper(data.Application.MainWindowHandle));if(selected!=null&&selected.Length>0)ui.Selection.SetElementIds(selected);
   }return Result.Succeeded;
  }catch(Exception ex){message=ex.Message;return Result.Failed;}}
 }
}
