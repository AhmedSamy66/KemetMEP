using System;
using System.Windows;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using Cantilever.Handlers;
using Cantilever.UI.ViewModels;
using Cantilever.UI.Views;

namespace Cantilever.Commands
{
    /// <summary>
    /// Entry point of the Cantilever add-in. The MEP Panel ribbon button calls it by its full name:
    /// "Cantilever.Commands.CantileverCommand". It only opens the modeless window; runs happen later in the
    /// ExternalEvent handler, so Revit stays usable (e.g. to change the selection) while the window is open.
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
                // ExternalEvents must be created here, inside the command, where the Revit API context is valid.
                CantileverRunHandler runHandler = new CantileverRunHandler(document);
                CantileverViewModel viewModel = new CantileverViewModel(runHandler.TryRaise);
                runHandler.RunFinished += viewModel.ShowRunResult;

                CantileverWindow window = new CantileverWindow(viewModel, uiApplication.MainWindowHandle);

                // The window belongs to this project: it goes when the project is closed.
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
