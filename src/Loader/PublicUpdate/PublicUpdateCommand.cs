using System;
using System.Diagnostics;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using WFAS.HotUpdate;

namespace WFAS.Calculations
{
    [Transaction(TransactionMode.ReadOnly)]
    public sealed class PublicUpdateCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            if(WFAS.Update.Revit.VersionedPort.Active)return WFAS.Update.Revit.VersionedPort.Show();
            try
            {
                string year = data.Application.Application.VersionNumber;
                var channel = PublicReleaseCatalog.LocalChannel(PublicProduct.Calculations,year);
                Version current = System.Reflection.AssemblyName.GetAssemblyName(Dispatch.Active ?? Dispatch.Initial).Version;
                var release = PublicReleaseCatalog.Check(PublicProduct.Calculations,year,channel);
                if (release == null) { TaskDialog.Show("ВКиПТ Расчёты","Нет опубликованного выпуска. Канал: " + channel); return Result.Succeeded; }
                if (!ReleaseChannelPolicy.IsNewer(release.Version,current))
                {
                    TaskDialog.Show("ВКиПТ Расчёты","Установлена актуальная или более новая версия. Канал: "+channel);
                    return Result.Succeeded;
                }
                var dialog = new TaskDialog("ВКиПТ Расчёты") { MainInstruction="Доступна версия " + release.Tag,
                    MainContent="Канал: " + channel + "\nRevit: " + year +
                    "\nАвтоматическая установка пока отключена до проверки подлинности и приёмки.",
                    CommonButtons=TaskDialogCommonButtons.Close };
                dialog.AddCommandLink(TaskDialogCommandLinkId.CommandLink1,"Открыть официальный выпуск");
                if (dialog.Show() == TaskDialogResult.CommandLink1)
                    Process.Start(new ProcessStartInfo(release.ReleaseUrl) { UseShellExecute=true });
                return Result.Succeeded;
            }
            catch (Exception ex) { TaskDialog.Show("ВКиПТ Расчёты","Не удалось проверить обновление: " + ex.GetType().Name); return Result.Cancelled; }
        }
    }
}
