using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Hangers.Models;

namespace Hangers.Services
{
    /// <summary>Lists the loaded links the dialog offers (the support families ship with the add-in: Helpers.HangersFamilies).</summary>
    internal sealed class SupportFamilyService
    {
        /// <summary>
        /// Every loaded link with its count of ducts, pipes and cable trays: the window offers a link only for a category it has, so the
        /// structural model (no MEP elements) is never offered - users took this list for the file the supports hang from.
        /// </summary>
        public List<LinkItem> GetLoadedLinks(Document document)
        {
            List<LinkItem> links = new List<LinkItem>();
            foreach (RevitLinkInstance link in new FilteredElementCollector(document).OfClass(typeof(RevitLinkInstance)).Cast<RevitLinkInstance>())
            {
                Document linkDocument = link.GetLinkDocument();
                if (linkDocument == null) continue;

                int ducts = Count(linkDocument, BuiltInCategory.OST_DuctCurves);
                int pipes = Count(linkDocument, BuiltInCategory.OST_PipeCurves);
                int trays = Count(linkDocument, BuiltInCategory.OST_CableTray);
                Dictionary<SupportCategory, int> counts = new Dictionary<SupportCategory, int>
                {
                    { SupportCategory.Duct, ducts },
                    { SupportCategory.SinglePipe, pipes },
                    { SupportCategory.DoublePipe, pipes },
                    { SupportCategory.CableTray, trays }
                };
                links.Add(new LinkItem(link.Id, link.Name, counts));
            }
            return links.OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        private static int Count(Document document, BuiltInCategory category)
        {
            return new FilteredElementCollector(document).OfCategory(category).WhereElementIsNotElementType().GetElementCount();
        }
    }
}
