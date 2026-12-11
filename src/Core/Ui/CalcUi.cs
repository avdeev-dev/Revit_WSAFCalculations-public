using System;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace WFAS.Calculations.Ui
{
    // Native WPF modal controls; Revit API access stays on the calling command thread.
    internal static class CalcUi
    {
        internal static bool RevitDark()
        {
            try { return Autodesk.Revit.UI.UIThemeManager.CurrentTheme == Autodesk.Revit.UI.UITheme.Dark; }
            catch { return false; }
        }
        internal static Grid Layout(int columns, params double[] rows)
        {
            var g=new Grid();
            for(int i=0;i<columns;i++)g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
            foreach(double row in rows)g.RowDefinitions.Add(new RowDefinition{Height=row==0?GridLength.Auto:new GridLength(row,GridUnitType.Star)});
            return g;
        }
        internal static void Put(Grid g,UIElement child,int row,int column=0,int span=1)
        {
            Grid.SetRow(child,row);Grid.SetColumn(child,column);Grid.SetColumnSpan(child,span);
            if(child is FrameworkElement element)element.Margin=new Thickness(4);
            g.Children.Add(child);
        }
        internal static TextBox Edit(FluentDialog f,string value="",double width=double.NaN)
        {
            var box=f.Edit(value,256);box.Width=width;box.Margin=new Thickness(4);return box;
        }
        internal static TextBox Output(FluentDialog f)
        {
            var box=f.Edit("",int.MaxValue);box.IsReadOnly=true;box.AcceptsReturn=true;box.TextWrapping=TextWrapping.Wrap;
            box.VerticalContentAlignment=VerticalAlignment.Top;box.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            box.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
            var scroll=new ScrollViewer();FluentScroll.Apply(scroll,f.Card,f.BorderBrushSoft,f.Accent);
            if(scroll.Resources.Contains(typeof(System.Windows.Controls.Primitives.ScrollBar)))box.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)]=scroll.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)];
            return box;
        }
        internal static Button Close(FluentDialog f)
        {
            var close=f.MakeButton("Закрыть");close.IsCancel=true;return close;
        }
        internal static double Number(TextBox field,double min,double max,string name)
        {
            if(!double.TryParse(field.Text.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out double value)||
                double.IsNaN(value)||double.IsInfinity(value)||value<min||value>max)
                throw new ArgumentException("Проверьте "+name);
            return value;
        }
        internal static string Version => typeof(CalcUi).Assembly.GetName().Version.ToString(3);
    }

    // DataTable stores only DTO cells and per-row identity. DataGrid is a real
    // WPF control, with native edit/selection/virtualization. No WinForms host.
    internal sealed class CalcGrid
    {
        readonly DataTable table=new DataTable();
        internal DataGrid View { get; }
        internal DataRowView[] Rows => table.DefaultView.Cast<DataRowView>().ToArray();
        internal DataRowView[] Selected => View.SelectedItems.OfType<DataRowView>().ToArray();
        internal DataRowView Current => View.CurrentItem as DataRowView ?? View.SelectedItem as DataRowView;
        internal event Action Changed;
        internal CalcGrid(FluentDialog f,string[] headers,bool readOnly,bool fill=false)
        {
            View=FluentTable.Create(f);View.IsReadOnly=readOnly;View.CanUserSortColumns=false;
            for(int i=0;i<headers.Length;i++){
                string key="C"+i;table.Columns.Add(key,typeof(object));
                var col=FluentTable.TextColumn(f,headers[i],key,1,readOnly,85);
                if(!fill)col.Width=DataGridLength.SizeToHeader;
                View.Columns.Add(col);
            }
            table.Columns.Add("Identity",typeof(object));
            View.ItemsSource=table.DefaultView;
            table.ColumnChanged+=(s,e)=>Changed?.Invoke();
        }
        internal void Choice(FluentDialog f,int index,string header,string[] choices)
        {
            View.Columns.RemoveAt(index);View.Columns.Insert(index,FluentTable.ComboColumn(f,header,"C"+index,choices,1,150));
        }
        internal void ReadOnly(int index)=>View.Columns[index].IsReadOnly=true;
        internal void Add(object identity,params object[] values)
        {
            var row=table.NewRow();
            for(int i=0;i<values.Length;i++)row[i]=values[i]??DBNull.Value;
            row["Identity"]=identity??DBNull.Value;table.Rows.Add(row);
        }
        internal void Clear()=>table.Rows.Clear();
        internal bool Commit()=>View.CommitEdit(DataGridEditingUnit.Cell,true)&&View.CommitEdit(DataGridEditingUnit.Row,true);
        internal void ClearSelection()=>View.UnselectAll();
        internal void Select(DataRowView row)=>View.SelectedItems.Add(row);
        internal static object Identity(DataRowView row)=>row["Identity"];
        internal static object Cell(DataRowView row,int index)=>row["C"+index]==DBNull.Value?null:row["C"+index];
        internal static void Set(DataRowView row,int index,object value)=>row["C"+index]=value??DBNull.Value;
    }
}
