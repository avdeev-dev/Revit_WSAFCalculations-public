using System;
using WFAS.Calculations.Norms;
namespace WFAS.Calculations {
 public enum CheckMode { None, PublicWater, AdministrativeWater, IndustrialWater, HangingRain, NonCalculatedDrain }
 public static class PipeChecks {
  public static bool Valid(double? x) => x.HasValue && !double.IsNaN(x.Value) && !double.IsInfinity(x.Value) && x.Value>0;
  public static double? Limit(CheckMode mode,double? diameter) {
   switch(mode){case CheckMode.PublicWater:return Sp30.MaxVelocity("общественное");case CheckMode.AdministrativeWater:return Sp30.MaxVelocity("административно-бытовое");case CheckMode.IndustrialWater:return Sp30.MaxVelocity("производственное");case CheckMode.HangingRain:return Sp30.RainHangingSlopeMin*1000;case CheckMode.NonCalculatedDrain:return Valid(diameter)?(double?)(Sp30.SlopeOneOverD(diameter.Value)*1000):null;default:return null;}
  }
  public static string Evaluate(CheckMode mode,double? actual,double? limit){if(mode==CheckMode.None||!actual.HasValue||double.IsNaN(actual.Value)||double.IsInfinity(actual.Value)||actual.Value<0||!Valid(limit))return "Нет данных / не применено"; bool water=mode==CheckMode.PublicWater||mode==CheckMode.AdministrativeWater||mode==CheckMode.IndustrialWater; return (water?actual.Value<=limit.Value+1e-9:actual.Value>=limit.Value-1e-9)?"Критерий выполнен":"Замечание";}
 }
}
