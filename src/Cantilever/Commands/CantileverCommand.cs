using System;
using System.Collections.Generic;
using System.Windows;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using Cantilever.Handlers;
using Cantilever.Models;
using Cantilever.Services;
using Cantilever.UI.ViewModels;
using Cantilever.UI.Views;

namespace Cantilever.Commands
{
    /// <summary>
    /// Entry point of the Cantilever add-in. The MEP Panel ribbon button calls it by its full name:
    /// "Cantilever.Commands.CantileverCommand". It only opens the modeless window; picks and runs happen later in the
    /// ExternalEvent handlers, so Revit stays usable (e.g. to change the selection) while the window is open.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    public class CantileverCommand : IExternalCommand
    {
        private const string DialogTitle = "Cantilever";

        // One window at a time: a second click on the button brings the open (maybe forgotten) window to the front.
        private static CantileverWindow _openWindow;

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
                IList<FamilyItem> families = new CantileverFamilyService().GetGenericModelTypes(document);

                // ExternalEvents must be created here, inside the command, where the Revit API context is valid.
                CantileverRunHandler runHandler = new CantileverRunHandler(document);
                PickHandler pickHandler = new PickHandler(document);
                CantileverViewModel viewModel = new CantileverViewModel(families, runHandler.TryRaise, pickHandler.TryRaise);
                runHandler.RunFinished += viewModel.ShowRunResult;
                pickHandler.PickFinished += viewModel.ShowPickResult;

                CantileverWindow window = new CantileverWindow(viewModel, uiApplication.MainWindowHandle);

                // The family list and the picks of the window belong to this project: the window goes when the project is closed.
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
                    pickHandler.Dispose();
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
