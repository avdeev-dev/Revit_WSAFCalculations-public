using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WFAS.Calculations
{
    // Fluent outline icons on a shared 32-unit grid, matching WFAS_Tools.
    // The same vector art is rendered at 16/32 px for light and dark Revit themes.
    internal static class FluentRibbonIcons
    {
        static readonly Dictionary<string,string[]> Art=new Dictionary<string,string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Basic"]=new[]{
                "M7,3 H25 V29 H7 Z M10,7 H22 V12 H10 Z M10,16 H13 V19 H10 Z M18,16 H21 V19 H18 Z M10,22 H13 V25 H10 Z M18,22 H21 V25 H18 Z",
                "M15,16 H16 M15,22 H16"
            },
            ["Model"]=new[]{
                "M4,16 H11 L17,8 H27 M11,16 L17,24 H27 M17,8 V24 M4,12 V20",
                "M23,4 L28,8 L23,12 M23,20 L28,24 L23,28"
            },
            ["Check"]=new[]{
                "M5,4 H14 V28 H5 M5,9 H10 M5,15 H10 M5,21 H10 M21,5 V18 M18,8 L21,5 L24,8 M18,15 L21,18 L24,15",
                "M18,25 L22,29 L29,22"
            },
            ["Network"]=new[]{
                "M6,16 H15 L25,6 M15,16 L25,26 M6,13 A3,3 0 1 1 5.99,13 Z M25,3 A3,3 0 1 1 24.99,3 Z M25,23 A3,3 0 1 1 24.99,23 Z",
                "M15,13 A3,3 0 1 1 14.99,13 Z"
            },
            ["Demand"]=new[]{
                "M16,3 C12,9 8,14 8,19 A8,8 0 0 0 24,19 C24,14 20,9 16,3 Z",
                "M12,19 L15,22 L21,15"
            },
            ["Smart"]=new[]{
                "M16,3 L19,11 L28,14 L19,17 L16,26 L13,17 L4,14 L13,11 Z",
                "M25,3 V8 M22,5 H28 M26,22 V29 M23,25 H29"
            },
            ["Update"]=new[]{
                "M5,14 A11,11 0 0 1 25,8 L28,11 M28,4 V11 H21 M27,19 A11,11 0 0 1 7,24 L4,21 M4,28 V21 H11",
                "M16,10 V21 M12,17 L16,21 L20,17"
            },
            ["Developer"]=new[]{
                "M16,3 L19,3 L20,7 L24,9 L28,8 L30,12 L27,15 V18 L30,21 L28,25 L24,24 L20,26 L19,30 H13 L12,26 L8,24 L4,25 L2,21 L5,18 V15 L2,12 L4,8 L8,9 L12,7 L13,3 Z M16,11 A5,5 0 1 1 15.99,11 Z",
                ""
            }
        };
        static readonly Dictionary<string,BitmapSource> Cache=new Dictionary<string,BitmapSource>(StringComparer.OrdinalIgnoreCase);
        static readonly object Gate=new object();

        internal static BitmapSource Get(string id,int size,bool dark)
        {
            if((size!=16&&size!=32)||!Art.TryGetValue(id??"",out var paths))return null;
            string key=id+size+(dark?"d":"l");
            lock(Gate)
            {
                if(Cache.TryGetValue(key,out var cached))return cached;
                Color normal=dark?Color.FromRgb(214,223,231):Color.FromRgb(65,78,90);
                Color accent=dark?Color.FromRgb(151,186,207):Color.FromRgb(51,104,134);
                var visual=new DrawingVisual();
                using(var dc=visual.RenderOpen())
                {
                    dc.PushTransform(new ScaleTransform(size/32.0,size/32.0));
                    dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,32,32));
                    Draw(dc,paths[0],normal,size==16?2.5:2.0);
                    if(!string.IsNullOrEmpty(paths[1]))Draw(dc,paths[1],accent,size==16?2.5:2.0);
                    dc.Pop();
                }
                var bitmap=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);
                bitmap.Render(visual);bitmap.Freeze();Cache.Add(key,bitmap);return bitmap;
            }
        }
        static void Draw(DrawingContext dc,string path,Color color,double thickness)
        {
            var geometry=Geometry.Parse(path);
            var brush=new SolidColorBrush(color);brush.Freeze();
            var pen=new Pen(brush,thickness){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
            pen.Freeze();dc.DrawGeometry(null,pen,geometry);
        }
    }
}