using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using FillParameters.Services;
using KemetKit;

namespace FillParameters.Handlers
{
    /// <summary>Re-reads the loaded Revit links of the active project (the Refresh button next to the link list).</summary>
    internal sealed class LinkListHandler : ExternalEventHandlerBase<object>
    {
        private readonly Document _document;

        /// <param name="document">The project the window was opened for: its links are listed, whichever project is active.</param>
        public LinkListHandler(Document document)
        {
            _document = document;
        }

        public event Action<IList<string>> LinksLoaded;

        protected override void HandleRequest(UIApplication application, object request)
        {
            IList<string> linkNames = _document.IsValidObject
                ? RevitLinkService.GetLoadedLinkNames(_document)
                : new List<string>();

            Action<IList<string>> loaded = LinksLoaded;
            if (loaded != null)
            {
                loaded(linkNames);
            }
        }
    }
}
