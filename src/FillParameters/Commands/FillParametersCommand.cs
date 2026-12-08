using System;
using System.Windows;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using FillParameters.Handlers;
using FillParameters.Services;
using FillParameters.UI.ViewModels;
using FillParameters.UI.Views;

namespace FillParameters.Commands
{
    /// <summary>
    /// Entry point of the Fill Parameters add-in. The MEP Panel ribbon button calls it by its full name:
    /// "FillParameters.Commands.FillParametersCommand". It only opens the modeless window;
    /// all Revit work happens later in the ExternalEvent handlers.
    /// </summary>
    [Transaction(TransactionMode.Manual)]
    public class FillParametersCommand : IExternalCommand
    {
        // One window at a time: a second click on the button brings the open window to the front.
        private static FillParametersWindow _openWindow;

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            try
            {
                if (_openWindow != null)
                {
                    if (_openWindow.WindowState == WindowState.Minimized)
                    {
                        _openWindow.WindowState = WindowState.Normal;
                    }

                    _openWindow.Activate();
                    return Result.Succeeded;
                }

                UIApplication uiApplication = commandData.Application;
                UIDocument uiDocument = uiApplication.ActiveUIDocument;
                if (uiDocument == null)
                {
                    TaskDialog.Show("Fill Parameters", "Open a project first.");
                    return Result.Cancelled;
                }

                // ExternalEvents must be created here, inside the command, where the Revit API context is valid.
                Document document = uiDocument.Document;
                var fillHandler = new FillParametersHandler(document);
                var linkListHandler = new LinkListHandler(document);

                var viewModel = new FillParametersViewModel(
                    fillHandler.TryRaise,
                    () => linkListHandler.TryRaise(null),
                    RevitLinkService.GetLoadedLinkNames(document));
                fillHandler.Completed += viewModel.ShowFillResult;
                linkListHandler.LinksLoaded += viewModel.ShowLinkNames;

                var window = new FillParametersWindow(viewModel, uiApplication.MainWindowHandle);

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
                    fillHandler.Dispose();
                    linkListHandler.Dispose();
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
