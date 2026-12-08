using Autodesk.Revit.DB;
using Autodesk.Revit.UI.Selection;

namespace Cantilever.Helpers
{
    /// <summary>Lets the user pick only ducts, pipes and cable trays.</summary>
    internal sealed class MepCurveSelectionFilter : ISelectionFilter
    {
        public bool AllowElement(Element element)
        {
            return MepCurveSizeHelper.IsSupported(element);
        }

        public bool AllowReference(Reference reference, XYZ position)
        {
            return false;
        }
    }
}
