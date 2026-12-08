using System;
using System.Collections.Generic;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using SupportPlacing.Helpers;
using SupportPlacing.Models;
using SupportPlacing.Services;
using SupportPlacing.UI.ViewModels;
using SupportPlacing.UI.Views;

namespace SupportPlacing.Commands
{
    /// <summary>
    /// Entry point of the SupportPlacing add-in ("Hangers"). The MEP Panel ribbon button calls it by its full name:
    /// "SupportPlacing.Commands.SupportPlacingCommand". It only shows the dialog and hands the choices to the services.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    public class SupportPlacingCommand : IExternalCommand
    {
        private const string DialogTitle = "Hangers";

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            UIApplication uiApplication = commandData.Application;
            UIDocument uiDocument = uiApplication.ActiveUIDocument;
            if (uiDocument == null)
            {
                TaskDialog.Show(DialogTitle, "Open a project first.");
                return Result.Cancelled;
            }

            try
            {
                SupportFamilyService familyService = new SupportFamilyService();
                IList<FamilyItem> families = familyService.GetSupportFamilies(uiDocument.Document);
                IList<LinkItem> links = familyService.GetLoadedLinks(uiDocument.Document);

                SupportPlacingViewModel viewModel = new SupportPlacingViewModel(families, links);
                SupportPlacingWindow window = new SupportPlacingWindow(viewModel, uiApplication.MainWindowHandle);
                if (window.ShowDialog() != true) return Result.Cancelled;

                RunReport report = RunWithProgress(uiApplication, uiDocument, viewModel);
                ShowReport(report, viewModel.Mode);
                return Result.Succeeded;
            }
            catch (UserFacingException ex)
            {
                TaskDialog.Show(DialogTitle, ex.Message);
                return Result.Cancelled;
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                return Result.Cancelled; // user pressed Esc during a pick
            }
            catch (Exception ex)
            {
                message = ex.Message;
                return Result.Failed;
            }
        }

        private static RunReport RunWithProgress(UIApplication uiApplication, UIDocument uiDocument, SupportPlacingViewModel viewModel)
        {
            ProgressWindow progress = new ProgressWindow(uiApplication.MainWindowHandle);
            progress.Show();
            try
            {
                SupportRunService runService = new SupportRunService(uiDocument, viewModel.Settings);
                return runService.Run(viewModel.Mode, progress);
            }
            finally
            {
                progress.CloseWhenDone();
            }
        }

        private static void ShowReport(RunReport report, RunMode mode)
        {
            TaskDialog dialog = new TaskDialog(DialogTitle);
            dialog.MainInstruction = mode == RunMode.Create ? "Create finished" : "Update finished";
            dialog.MainContent = report.ToText(mode);
            dialog.Show();
        }
    }
}
