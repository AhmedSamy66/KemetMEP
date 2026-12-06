using Autodesk.Revit.DB;
using Autodesk.Revit.UI.Selection;

namespace FillParameters.Helpers
{
    /// <summary>Lets the user pick family instances only (the elements the room parameters are written to).</summary>
    internal sealed class FamilyInstanceSelectionFilter : ISelectionFilter
    {
        public bool AllowElement(Element element)
        {
            return element is FamilyInstance;
        }

        public bool AllowReference(Reference reference, XYZ position)
        {
            return false;
        }
    }
}
