using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using SupportPlacing.Models;

namespace SupportPlacing.Services
{
    /// <summary>Lists what the dialog offers: support family types and loaded links.</summary>
    internal sealed class SupportFamilyService
    {
        public List<FamilyItem> GetSupportFamilies(Document document)
        {
            return new FilteredElementCollector(document)
                .OfClass(typeof(FamilySymbol))
                .OfCategory(BuiltInCategory.OST_GenericModel)
                .Cast<FamilySymbol>()
                .Select(symbol => new FamilyItem { Id = symbol.Id, Display = symbol.FamilyName + " : " + symbol.Name })
                .OrderBy(item => item.Display, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        public List<LinkItem> GetLoadedLinks(Document document)
        {
            return new FilteredElementCollector(document)
                .OfClass(typeof(RevitLinkInstance))
                .Cast<RevitLinkInstance>()
                .Where(link => link.GetLinkDocument() != null)
                .Select(link => new LinkItem { Id = link.Id, Display = link.Name })
                .OrderBy(item => item.Display, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }
    }
}
