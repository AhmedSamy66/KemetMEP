using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Cantilever.Models;

namespace Cantilever.Services
{
    /// <summary>Lists the family types the dialog offers: every Generic Model type of the project, as in the old add-in.</summary>
    internal sealed class CantileverFamilyService
    {
        public List<FamilyItem> GetGenericModelTypes(Document document)
        {
            return new FilteredElementCollector(document)
                .OfClass(typeof(FamilySymbol))
                .OfCategory(BuiltInCategory.OST_GenericModel)
                .Cast<FamilySymbol>()
                .Select(symbol => new FamilyItem { Id = symbol.Id, Display = symbol.FamilyName + " : " + symbol.Name })
                .OrderBy(item => item.Display, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }
    }
}
