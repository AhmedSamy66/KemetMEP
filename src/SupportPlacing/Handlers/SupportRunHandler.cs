using System;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using SupportPlacing.Helpers;
using SupportPlacing.Models;
using SupportPlacing.Services;
using SupportPlacing.UI.Views;
using KemetKit;

namespace SupportPlacing.Handlers
{
    /// <summary>
    /// Runs Create / Update when Revit is ready for API calls (the window is modeless, so it can not call the API itself).
    /// The run reads the selection at that moment, so the user can change it while the window stays open.
    /// </summary>
    internal sealed class SupportRunHandler : ExternalEventHandlerBase<RunRequest>
    {
        private readonly Document _document;

        /// <param name="document">The project the window was opened for: its family and link lists belong to it.</param>
        public SupportRunHandler(Document document)
        {
            _document = document;
        }

        /// <summary>Raised on Revit's thread when a run is over: the request, its report (null when it did not run) and an error (null when none).</summary>
        public event Action<RunRequest, RunReport, string> RunFinished;

        protected override void HandleRequest(UIApplication application, RunRequest request)
        {
            RunReport report = null;
            string error = null;
            try
            {
                UIDocument uiDocument = application.ActiveUIDocument;
                if (!_document.IsValidObject)
                {
                    error = "The project this window was opened for is closed. Close the window.";
                }
                else if (uiDocument == null || !uiDocument.Document.Equals(_document))
                {
                    error = "This window belongs to \"" + _document.Title + "\". Switch back to it, or close the window and click Hangers in the active project.";
                }
                else
                {
                    report = RunWithProgress(application, uiDocument, request);
                }
            }
            catch (UserFacingException ex)
            {
                error = ex.Message;
            }
            catch (Exception ex)
            {
                error = "The run failed: " + ex.Message;
            }

            Action<RunRequest, RunReport, string> handler = RunFinished;
            if (handler != null) handler(request, report, error);
        }

        private static RunReport RunWithProgress(UIApplication application, UIDocument uiDocument, RunRequest request)
        {
            IntPtr revitWindow = application.MainWindowHandle;
            ProgressWindow progress = new ProgressWindow(revitWindow);
            progress.Show();
            // The run pumps window messages for the progress bar and Cancel: without this, clicks in the model would reach Revit
            // while the transaction is open.
            RevitWindowHelper.SetInputEnabled(revitWindow, false);
            try
            {
                SupportRunService runService = new SupportRunService(uiDocument, request.Settings);
                return runService.Run(request.Mode, progress);
            }
            finally
            {
                // Revit first, then close: closing an owned window while its owner is disabled would send the focus to another application.
                RevitWindowHelper.SetInputEnabled(revitWindow, true);
                progress.CloseWhenDone();
            }
        }
    }
}
