using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using Autodesk.Revit.UI;
using WFAS.ToolsRegistry;

namespace WFAS.Calculations
{
    public sealed class App : IExternalApplication
    {
        static readonly ToolRegistry Registry = ToolsRegistryCatalog.Create();
        readonly Dictionary<string, PushButton> buttons = new Dictionary<string, PushButton>(StringComparer.Ordinal);
        bool themeSubscribed;

        public Result OnStartup(UIControlledApplication app)
        {
            try
            {
                const string tab = "ВКиПТ Расчеты";
                Dispatch.Initialize(RevitYear());
                app.CreateRibbonTab(tab);
                var panel = app.CreateRibbonPanel(tab, "Расчёты");
                Add(panel, "Basic", "Калькуляторы", typeof(BasicProxy));
                Add(panel, "Model", "Расчёт по трубам", typeof(ModelProxy));
                Add(panel, "Check", "Проверка труб", typeof(CheckProxy));
                Add(panel, "Network", "Расходы по сети", typeof(NetworkProxy));
                Add(panel, "Demand", "Расходы СП 30", typeof(DemandProxy));
                Add(panel, "Smart", "SMART SML", typeof(SmartProxy));
                Add(panel, "Update", "Обновить", typeof(PublicUpdateCommand));
                try { app.ThemeChanged += OnThemeChanged; themeSubscribed = true; }
                catch (Exception ex) { Trace.WriteLine(ex); }
                RefreshIcons();
                if (WFAS.Update.Revit.VersionedPort.Active) app.Idling += WFAS.Update.Revit.VersionedPort.OnIdle;
                else app.Idling += HotUpdateQueue.OnIdle;
                return Result.Succeeded;
            }
            catch (Exception ex) { TaskDialog.Show("ВКиПТ Расчеты", ex.Message); return Result.Failed; }
        }

        static string RevitYear()
        {
            foreach (var m in Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>())
                if (m.Key == "RevitVersion") return m.Value;
            throw new InvalidOperationException("Revit target year missing.");
        }

        void Add(RibbonPanel panel, string id, string label, Type command)
        {
            if (!Registry.IsVisible(id, ToolMode.Work)) return;
            var data = new PushButtonData("WFASCalc" + id, label, Assembly.GetExecutingAssembly().Location, command.FullName);
            data.ToolTip = label;
            var button = panel.AddItem(data) as PushButton;
            if (button != null) buttons.Add(id, button);
        }

        void OnThemeChanged(object sender, EventArgs args) => RefreshIcons();

        void RefreshIcons()
        {
            bool dark;
            try { dark = UIThemeManager.CurrentTheme == UITheme.Dark; }
            catch (Exception ex) { Trace.WriteLine(ex); return; }
            foreach (var item in buttons)
            {
                try
                {
                    item.Value.Image = FluentRibbonIcons.Get(item.Key, 16, dark);
                    item.Value.LargeImage = FluentRibbonIcons.Get(item.Key, 32, dark);
                }
                catch (Exception ex) { Trace.WriteLine(ex); }
            }
        }

        public Result OnShutdown(UIControlledApplication app)
        {
            if (themeSubscribed) { app.ThemeChanged -= OnThemeChanged; themeSubscribed = false; }
            buttons.Clear();
            app.Idling -= HotUpdateQueue.OnIdle;
            app.Idling -= WFAS.Update.Revit.VersionedPort.OnIdle;
            WFAS.Update.Revit.VersionedPort.Shutdown();
            return Result.Succeeded;
        }
    }
}
