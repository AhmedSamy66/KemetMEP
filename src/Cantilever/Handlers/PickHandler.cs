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
    /// Lets the user pick the wall or the element while the modeless window waits (PickObject needs a valid API context, so the old
    /// add-in's direct call from the button was not allowed). Whatever happens, <see cref="PickFinished"/> is raised exactly once.
    /// </summary>
    internal sealed class PickHandler : ExternalEventHandlerBase<PickKind>
    {
        private readonly PickService _pickService = new PickService();
        private readonly Document _document;

        /// <param name="document">The project the window was opened for.</param>
        public PickHandler(Document document)
        {
            _document = document;
        }

        public event Action<PickResult> PickFinished;

        protected override void HandleRequest(UIApplication application, PickKind request)
        {
            PickResult result;
            try
            {
                UIDocument uiDocument = WindowDocumentHelper.GetWindowDocument(application, _document);
                result = request == PickKind.Wall ? _pickService.PickWall(uiDocument) : _pickService.PickMepElement(uiDocument);
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                result = new PickResult { Kind = request, IsCancelled = true };
            }
            catch (UserFacingException ex)
            {
                result = new PickResult { Kind = request, Error = ex.Message };
            }
            catch (Exception ex)
            {
                result = new PickResult { Kind = request, Error = "The pick failed: " + ex.Message };
            }

            Action<PickResult> handler = PickFinished;
            if (handler != null) handler(result);
        }
    }
}
