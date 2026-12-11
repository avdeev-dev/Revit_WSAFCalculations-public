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
            var background=window.Background.ToString();
            Find("Тёмная тема").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(darkTheme&&background!=window.Background.ToString()&&Find("Светлая тема")!=null,"theme switch");
            selector.SelectedItem="Папка";
            Walk<TextBox>(window).Single().Text=@"C:\WFAS\LOCAL_UPDATE";
            Find("Сохранить источник").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(saved==1&&source=="Folder"&&folder==@"C:\WFAS\LOCAL_UPDATE","folder source saved");
            Find("Проверить").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(checkedCount==1&&!selector.IsEnabled&&!Find("Установить обновление").IsEnabled&&!Find("Вернуться к предыдущей версии").IsEnabled,"busy locks source/install/rollback");
            Check(Walk<ProgressBar>(window).Single().Visibility==Visibility.Visible,"busy progress");
        }finally{window.Close();}
        Console.WriteLine("PASS "+checks+" current Update3 UI/icon assertions; no live Revit.");
        return 0;
    }
}
