using System;
using System.IO;
using System.Reflection;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
namespace WFAS.Update.Revit
{
    public static class VersionedPort
    {
        const string Prefix="WFAS.Calculations.Update2";
        static PortRuntime runtime;
        internal static bool Active=>AppDomain.CurrentDomain.GetData(Prefix+".Versioned") is bool active&&active;
        public static Assembly Initialize(string year,string hash,string version)
        {
            if(!Active||runtime!=null)throw new InvalidOperationException("Invalid versioned startup.");
            runtime=new PortRuntime("WFAS_Calculations",year,"WFAS.Calculations.Core","WFAS.Calculations.Loader",Prefix,new[]{
                "WFAS.Calculations.CalcBasicCommand","WFAS.Calculations.CalcModelCommand","WFAS.Calculations.CheckCommand",
                "WFAS.Calculations.NetworkCommand","WFAS.Calculations.DemandCommand","WFAS.Calculations.SmartCommand"});
            return runtime.Initialize(Path.Combine(Path.GetDirectoryName(typeof(VersionedPort).Assembly.Location),"WFAS.Calculations.Core.dll"),hash,version);
        }
        internal static Result Run(string name,ExternalCommandData data,ref string message,ElementSet elements)=>runtime==null?Result.Failed:runtime.Run(name,data,ref message,elements);
        internal static Result Show()=>runtime==null?Result.Cancelled:runtime.Show();
        internal static void OnIdle(object sender,IdlingEventArgs args)=>runtime?.OnIdle(sender,args);
        internal static void Shutdown()=>runtime?.Shutdown();
    }
}
