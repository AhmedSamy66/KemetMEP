using Autodesk.Revit.DB;
using Autodesk.Revit.UI.Selection;

namespace FillParameters.Helpers
{
    /// <summary>Lets the user click linked elements that are rooms; everything else is not selectable.</summary>
    internal sealed class LinkedRoomSelectionFilter : ISelectionFilter
    {
        private static readonly ElementId RoomsCategoryId = new ElementId(BuiltInCategory.OST_Rooms);

        private readonly Document _hostDocument;

        public LinkedRoomSelectionFilter(Document hostDocument)
        {
            _hostDocument = hostDocument;
        }

        public bool AllowElement(Element element)
        {
            return true;
        }

        public bool AllowReference(Reference reference, XYZ position)
        {
            if (reference == null)
            {
                return false;
            }

            RevitLinkInstance linkInstance = _hostDocument.GetElement(reference) as RevitLinkInstance;
            Document linkDocument = linkInstance == null ? null : linkInstance.GetLinkDocument();
            if (linkDocument == null)
            {
                return false;
            }

            Element linkedElement = linkDocument.GetElement(reference.LinkedElementId);

            // Compare category ids, not category names: the name is localized (e.g. "Rooms" only in English Revit).
            return linkedElement != null
                && linkedElement.Category != null
                && linkedElement.Category.Id.Equals(RoomsCategoryId);
        }
    }
}
