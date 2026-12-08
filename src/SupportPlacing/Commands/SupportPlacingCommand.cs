using System;
using System.Collections.Generic;
using System.Windows;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using SupportPlacing.Handlers;
using SupportPlacing.Models;
using SupportPlacing.Services;
using SupportPlacing.UI.ViewModels;
using SupportPlacing.UI.Views;

namespace SupportPlacing.Commands
{
    /// <summary>
    /// Entry point of the SupportPlacing add-in ("Hangers"). The MEP Panel ribbon button calls it by its full name:
    /// "SupportPlacing.Commands.SupportPlacingCommand". It only opens the modeless window; the runs happen later in
    /// <see cref="SupportRunHandler"/>, so Revit stays usable (e.g. to change the selection) while the window is open.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    public class SupportPlacingCommand : IExternalCommand
    {
        private const string DialogTitle = "Hangers";

        // One window at a time: a second click on the button brings the open (maybe forgotten) window to the front.
        private static SupportPlacingWindow _openWindow;

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            if (_openWindow != null)
            {
                if (_openWindow.WindowState == WindowState.Minimized) _openWindow.WindowState = WindowState.Normal;
                _openWindow.Activate();
                return Result.Succeeded;
            }

            UIApplication uiApplication = commandData.Application;
            UIDocument uiDocument = uiApplication.ActiveUIDocument;
            if (uiDocument == null)
            {
                TaskDialog.Show(DialogTitle, "Open a project first.");
                return Result.Cancelled;
            }

            try
            {
                Document document = uiDocument.Document;
                SupportFamilyService familyService = new SupportFamilyService();
                IList<FamilyItem> families = familyService.GetSupportFamilies(document);
                IList<LinkItem> links = familyService.GetLoadedLinks(document);

                // ExternalEvents must be created here, inside the command, where the Revit API context is valid.
                SupportRunHandler runHandler = new SupportRunHandler(document);
                SupportPlacingViewModel viewModel = new SupportPlacingViewModel(families, links, runHandler.TryRaise);
                runHandler.RunFinished += viewModel.ShowRunResult;

                SupportPlacingWindow window = new SupportPlacingWindow(viewModel, uiApplication.MainWindowHandle);

                // The lists of the window belong to this project: the window goes when the project is closed.
                EventHandler<DocumentClosingEventArgs> onDocumentClosing = (sender, args) =>
                {
                    if (args.Document.Equals(document)) window.Close();
                };
                uiApplication.Application.DocumentClosing += onDocumentClosing;

                window.Closed += (sender, args) =>
                {
                    _openWindow = null;
                    uiApplication.Application.DocumentClosing -= onDocumentClosing;
                    viewModel.SaveUserSettings();
                    runHandler.Dispose();
                };

                _openWindow = window;
                window.Show();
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
