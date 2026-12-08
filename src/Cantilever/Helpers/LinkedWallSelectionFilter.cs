using Autodesk.Revit.DB;
using Autodesk.Revit.UI.Selection;

namespace Cantilever.Helpers
{
    /// <summary>
    /// Lets the user pick only walls inside linked models (ObjectType.LinkedElement). The old add-in let any linked element be picked
    /// and silently asked again until the pick was a wall.
    /// </summary>
    internal sealed class LinkedWallSelectionFilter : ISelectionFilter
    {
        private readonly Document _document;

        public LinkedWallSelectionFilter(Document document)
        {
            _document = document;
        }

        public bool AllowElement(Element element)
        {
            return element is RevitLinkInstance;
        }

        public bool AllowReference(Reference reference, XYZ position)
        {
            RevitLinkInstance link = _document.GetElement(reference.ElementId) as RevitLinkInstance;
            Document linkedDocument = link == null ? null : link.GetLinkDocument();
            return linkedDocument != null && linkedDocument.GetElement(reference.LinkedElementId) is Wall;
        }
    }
}
