using System;
namespace WFAS.Calculations {
 public static class PipeMetrics {
  public static double Surface(double diameterMm,double lengthM) { if (!(diameterMm>0) || !(lengthM>=0) || double.IsInfinity(diameterMm) || double.IsInfinity(lengthM)) throw new ArgumentOutOfRangeException(); return Math.PI*diameterMm/1000*lengthM; }
  public static double Insulation(double outerMm,double thicknessMm,double lengthM) { if (!(outerMm>0) || !(thicknessMm>=0) || double.IsInfinity(thicknessMm)) throw new ArgumentOutOfRangeException(); return (Calc.Volume(outerMm+2*thicknessMm,lengthM)-Calc.Volume(outerMm,lengthM))/1000; }
  public static double? AbsoluteSlope(double horizontalM,double deltaM) { if (horizontalM<=1e-9) return null; return Math.Abs(deltaM)/horizontalM; }
 }
}
