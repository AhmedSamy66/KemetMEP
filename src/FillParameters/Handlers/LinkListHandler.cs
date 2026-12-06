using System;
using System.Collections.Generic;
using Autodesk.Revit.UI;
using FillParameters.Services;

namespace FillParameters.Handlers
{
    /// <summary>Re-reads the loaded Revit links of the active project (the Refresh button next to the link list).</summary>
    internal sealed class LinkListHandler : ExternalEventHandlerBase<object>
    {
        public event Action<IList<string>> LinksLoaded;

        protected override void HandleRequest(UIApplication application, object request)
        {
            UIDocument uiDocument = application.ActiveUIDocument;
            IList<string> linkNames = uiDocument == null
                ? new List<string>()
                : RevitLinkService.GetLoadedLinkNames(uiDocument.Document);

            Action<IList<string>> loaded = LinksLoaded;
            if (loaded != null)
            {
                loaded(linkNames);
            }
        }
    }
}
