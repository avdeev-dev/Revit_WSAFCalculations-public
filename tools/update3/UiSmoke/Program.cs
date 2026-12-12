using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using WFAS.Update3.Wpf;
internal static class Program
{
    static int checks;
    static void Check(bool yes,string label){if(!yes)throw new Exception(label);checks++;Console.WriteLine("PASS "+label);}
    static IEnumerable<T> Walk<T>(DependencyObject obj) where T:DependencyObject
    {
        if(obj is T match)yield return match;
        foreach(var child in LogicalTreeHelper.GetChildren(obj).OfType<DependencyObject>())
            foreach(var nested in Walk<T>(child))yield return nested;
    }
    static byte[] Pixels(BitmapSource image){var b=new byte[image.PixelWidth*image.PixelHeight*4];image.CopyPixels(b,image.PixelWidth*4,0);return b;}
    static void CalcWindows()
    {
        foreach(bool dark in new[]{false,true}){
            var palette=WFAS.Calculations.Ui.FluentPaletteFactory.Make(dark);
            var f=new WFAS.Calculations.Ui.FluentDialog(IntPtr.Zero,"Calculation WPF smoke",850,580,600,420,palette);
            try{
                var table=new WFAS.Calculations.Ui.CalcGrid(f,new[]{"ID","Тип","Нагрузка"},false,true);
                table.ReadOnly(0);table.Choice(f,1,"Тип",new[]{"A","B"});
                table.Add(123L,"one",null,2.0);table.Add(456L,"two","A",3.0);
                var rows=table.Rows;
                Check(rows.Length==2&&Convert.ToInt64(WFAS.Calculations.Ui.CalcGrid.Identity(rows[0]))==123L,"WPF row DTO identity "+dark);
                int changes=0;table.Changed+=()=>changes++;
                WFAS.Calculations.Ui.CalcGrid.Set(rows[0],1,"B");
                WFAS.Calculations.Ui.CalcGrid.Set(rows[0],2,5.5);
                Check(changes>=2&&Convert.ToString(WFAS.Calculations.Ui.CalcGrid.Cell(rows[0],1))=="B"&&Convert.ToDouble(WFAS.Calculations.Ui.CalcGrid.Cell(rows[0],2))==5.5,"WPF edits invalidate prior output "+dark);
                table.ClearSelection();table.Select(rows[0]);table.Select(rows[1]);
                Check(table.Selected.Length==2&&table.View.Columns[0].IsReadOnly,"WPF selection and read-only identity "+dark);
                table.ClearSelection();Check(table.Selected.Length==0,"clear selection "+dark);
                var input=WFAS.Calculations.Ui.CalcUi.Edit(f,"2,5");
                Check(WFAS.Calculations.Ui.CalcUi.Number(input,0,10,"test")==2.5,"decimal comma "+dark);
                input.Text="NaN";bool rejected=false;try{WFAS.Calculations.Ui.CalcUi.Number(input,0,10,"test");}catch(ArgumentException){rejected=true;}
                Check(rejected,"invalid numeric input denied "+dark);
                var layout=WFAS.Calculations.Ui.CalcUi.Layout(1,0,1,0);
                WFAS.Calculations.Ui.CalcUi.Put(layout,f.Check("Подтверждение",false),0);
                WFAS.Calculations.Ui.CalcUi.Put(layout,table.View,1);
                WFAS.Calculations.Ui.CalcUi.Put(layout,WFAS.Calculations.Ui.CalcUi.Close(f),2);
                f.SetBody(layout);
                Check(table.View.EnableRowVirtualization&&table.View.EnableColumnVirtualization&&f.Content!=null,"native WPF layout and virtualization "+dark);
                table.Clear();Check(table.Rows.Length==0,"clear results "+dark);
            }finally{f.Close();}
        }
    }
    [STAThread]
    static int Main()
    {
        foreach(var id in new[]{"Basic","Model","Check","Network","Demand","Smart","Update"})
            foreach(int size in new[]{16,32}){
                var light=WFAS.Calculations.FluentRibbonIcons.Get(id,size,false);
                var dark=WFAS.Calculations.FluentRibbonIcons.Get(id,size,true);
                Check(light!=null&&dark!=null&&light.IsFrozen&&dark.IsFrozen&&light.PixelWidth==size&&dark.PixelHeight==size,"valid frozen "+id+" "+size);
                var l=Pixels(light);var d=Pixels(dark);
                Check(!l.SequenceEqual(d)&&Enumerable.Range(0,size*size).Any(i=>l[i*4+3]>0)&&Enumerable.Range(0,size*size).Any(i=>d[i*4+3]>0),"distinct visible themes "+id+" "+size);
                Check(ReferenceEquals(light,WFAS.Calculations.FluentRibbonIcons.Get(id,size,false)),"bounded cache "+id+" "+size);
            }
        bool darkTheme=false,busy=false;int checkedCount=0,saved=0;string source="GitHub",folder="";
        Update3ViewState State()=>new Update3ViewState("WFAS_Calculations","0.6.8","0.6.9","Готово","1 МиБ","Сегодня","0.6.7",busy,true,true,source,folder);
        var window=new Update3Window(IntPtr.Zero,State,()=>{checkedCount++;busy=true;},()=>{},()=>{},
            (s,f)=>{source=s;folder=f;saved++;},()=>darkTheme,v=>darkTheme=v);
        try{
            var controls=Walk<Button>(window).ToArray();
            Button Find(string caption)=>controls.Single(b=>Convert.ToString(b.Content)==caption);
            var selector=Walk<ComboBox>(window).Single();
            Check(selector.Items.Cast<object>().Select(x=>x.ToString()).SequenceEqual(new[]{"GitHub","Папка"}),"channel-free source list");
            Check(!Walk<TextBlock>(window).Any(t=>t.Text.Contains("Alpha")||t.Text.Contains("Stable")),"no channel labels");
            Check(Walk<TextBlock>(window).Any(t=>t.Text.Contains("безопасного момента простоя")),"hot update help");
            Check(Walk<TextBlock>(window).Any(t=>t.Text.Contains("Bootstrap")&&t.Text.Contains("полный установочный пакет")),"bootstrap migration help");
            Check(Find("Установить обновление").IsEnabled&&Find("Вернуться к предыдущей версии").IsEnabled,"initial actions");
            Check(window.WindowStyle==WindowStyle.None&&System.Windows.Shell.WindowChrome.GetWindowChrome(window)!=null,"shared Fluent caption");
            var scroll=Walk<ScrollViewer>(window).Single();
            if(!SystemParameters.HighContrast)
            {
                scroll.ApplyTemplate();selector.ApplyTemplate();Find("Проверить").ApplyTemplate();
                Check(scroll.Template.FindName("PART_VerticalScrollBar",scroll) is System.Windows.Controls.Primitives.ScrollBar,"Fluent scroll track");
                Check(selector.Template.FindName("PART_Popup",selector)!=null,"themed source popup");
                Check(Find("Проверить").Template.FindName("Frame",Find("Проверить"))!=null,"Fluent button frame");
            }
            var background=window.Background.ToString();
            Find("Тёмная тема").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(darkTheme&&background!=window.Background.ToString()&&Find("Светлая тема")!=null,"theme switch");
            Check(window.Background.ToString()==scroll.Background.ToString(),"scroll surface follows dark theme");
            Check(Find("Закрыть").Foreground.ToString()==window.Foreground.ToString(),"footer follows dark theme");
            selector.SelectedItem="Папка";
            Walk<TextBox>(window).Single().Text=@"C:\WFAS\LOCAL_UPDATE";
            Find("Сохранить источник").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(saved==1&&source=="Folder"&&folder==@"C:\WFAS\LOCAL_UPDATE","folder source saved");
            Find("Проверить").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(checkedCount==1&&!selector.IsEnabled&&!Find("Установить обновление").IsEnabled&&!Find("Вернуться к предыдущей версии").IsEnabled,"busy locks source/install/rollback");
            Check(Walk<ProgressBar>(window).Single().Visibility==Visibility.Visible,"busy progress");
        }finally{window.Close();}
        CalcWindows();
        Console.WriteLine("PASS "+checks+" current Update3 UI/icon/calculation-control assertions; no live Revit.");
        return 0;
    }
}
