using System;
using System.Collections.Generic;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using MepWizard.Branch;
using MepWizard.UI;

namespace MepWizard.Commands
{
    /// <summary>Ribbon "Settings": opens the settings window.</summary>
    [Transaction(TransactionMode.Manual)]
    public class SettingsCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            UIApplication uiapp = data.Application;
            try
            {
                var window = new SettingsWindow(() => App.OnSettingsChanged(uiapp));
                new WindowInteropHelper(window) { Owner = uiapp.MainWindowHandle };
                window.ShowDialog();
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                return Result.Failed;
            }
        }
    }
}
