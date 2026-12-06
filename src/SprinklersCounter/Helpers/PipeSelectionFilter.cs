using Autodesk.Revit.DB;
using Autodesk.Revit.UI.Selection;

namespace SprinklersCounter.Helpers
{
    /// <summary>Lets the user pick pipes only (straight, flexible or placeholder), so a stray click on a duct or a wall is ignored.</summary>
    internal sealed class PipeSelectionFilter : ISelectionFilter
    {
        public bool AllowElement(Element element)
        {
            return PipeNetworkHelper.IsPipeCurve(element);
        }

        public bool AllowReference(Reference reference, XYZ position)
        {
            return false;
        }
    }
}
