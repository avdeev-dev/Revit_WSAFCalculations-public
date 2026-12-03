using System;
namespace WFAS.Calculations {
 public static class Calc {
  static double Check(double x, bool positive=false) { if(double.IsNaN(x)||double.IsInfinity(x)||x<0||(positive&&x==0)) throw new ArgumentOutOfRangeException(); return x; }
  static double Area(double d) { return Math.PI*Math.Pow(Check(d,true)/1000,2)/4; }
  public static double Velocity(double q,double d) { return Check(q)/1000/Area(d); }
  public static double Diameter(double q,double v) { return 1000*Math.Sqrt(4*Check(q)/1000/(Math.PI*Check(v,true))); }
  public static double Volume(double d,double l) { return Area(d)*Check(l)*1000; }
  public static double Drop(double i,double l) { return Check(i)*Check(l); }
  public static double Slope(double drop,double l) { return Check(drop)/Check(l,true); }
  public static double Pressure(double h,double rho) { return Check(h)*Check(rho,true)*9.80665/1000; }
  public static double Head(double p,double rho) { return Check(p)*1000/(Check(rho,true)*9.80665); }
  public static double LinearLoss(double f,double l,double d,double v) { return Check(f)*Check(l)/(Check(d,true)/1000)*Math.Pow(Check(v),2)/(2*9.80665); }
  public static double LocalLoss(double k,double v) { return Check(k)*Math.Pow(Check(v),2)/(2*9.80665); }
  public static double[] Gravity(double d,double fill,double i,double n) { double r=Check(d,true)/2000; if(Check(fill,true)>=1) throw new ArgumentOutOfRangeException("fill"); double t=2*Math.Acos(1-2*fill); double a=r*r*(t-Math.Sin(t))/2; double v=Math.Pow(a/(r*t),2.0/3)*Math.Sqrt(Check(i))/Check(n,true); return new[]{v,a*v*1000}; }
  public static double Pump(double q,double h,double rho,double eta) { if(Check(eta,true)>1) throw new ArgumentOutOfRangeException("eta"); return Check(q)/1000*Check(h)*Check(rho,true)*9.80665/eta/1000; }
  public static double Expansion(double alpha,double l,double dt) { if(double.IsNaN(dt)||double.IsInfinity(dt)) throw new ArgumentOutOfRangeException("dt"); return Check(alpha)*Check(l)*dt*1000; }
  public static double Heating(double q,double rho,double cp,double dt) { return Check(q)/1000*Check(rho,true)*Check(cp,true)*Check(dt); }
 }
}
