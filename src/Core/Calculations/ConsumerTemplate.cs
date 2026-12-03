using System;
using System.Globalization;
namespace WFAS.Calculations {
 public sealed class ConsumerTemplate {
  public string Name {get;} public int N {get;} public int U {get;} public double Max {get;}
  private ConsumerTemplate(string name,int n,int u,double max){Name=name;N=n;U=u;Max=max;}
  public static double Number(string value){double x;if(!double.TryParse((value??"").Trim().Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out x)||double.IsNaN(x)||double.IsInfinity(x))throw new ArgumentException("Некорректное число");return x;}
  public static ConsumerTemplate Parse(string name,string n,string u,string max){int ni,ui;double m=Number(max);if(string.IsNullOrWhiteSpace(name)||!int.TryParse(n,out ni)||ni<1||!int.TryParse(u,out ui)||ui<0||m<=0)throw new ArgumentException("Проверьте имя, N, U и максимальный расход");return new ConsumerTemplate(name.Trim(),ni,ui,m);}
  public static bool WithinHeight(double z,double reference,double tolerance){if(double.IsNaN(z)||double.IsInfinity(z)||double.IsNaN(reference)||double.IsInfinity(reference)||double.IsNaN(tolerance)||double.IsInfinity(tolerance)||tolerance<0)throw new ArgumentException("Некорректный допуск Z");return Math.Abs(z-reference)<=tolerance;}
 }
}
