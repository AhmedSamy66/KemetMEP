using System;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Cantilever.Helpers;
using Cantilever.Models;
using Cantilever.Services;
using KemetKit;

namespace Cantilever.Handlers
{
    /// <summary>
    /// Places the supports when Revit is ready for API calls (the window is modeless, so it can not call the API itself).
    /// The run reads the selection at that moment, so the user can change it while the window stays open.
    /// </summary>
    internal sealed class CantileverRunHandler : ExternalEventHandlerBase<RunRequest>
    {
        private const string DialogTitle = "Cantilever";

        private readonly Document _document;

        /// <param name="document">The project the window was opened for: its family list belongs to it.</param>
        public CantileverRunHandler(Document document)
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
                UIDocument uiDocument = WindowDocumentHelper.GetWindowDocument(application, _document);
                CantileverRunService runService = new CantileverRunService(uiDocument, request);

                // Many selected elements can take a while: progress window + Cancel. One picked element is quick.
                report = request.Mode == RunMode.SelectedElements
                    ? ProgressRun.Run(application.MainWindowHandle, DialogTitle, "Element", progress => runService.Run(progress))
                    : runService.Run(null);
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
    }
}
