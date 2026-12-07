using System;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using MepWizard.UI.ViewModels;
using MepWizard.UI.Views;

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
                var viewModel = new SettingsViewModel(() => App.OnSettingsChanged(uiapp));
                var window = new SettingsWindow(viewModel, uiapp.MainWindowHandle);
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
