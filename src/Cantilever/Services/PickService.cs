using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using Cantilever.Helpers;
using Cantilever.Models;

namespace Cantilever.Services
{
    /// <summary>Asks the user to pick the wall or the element in the model. Esc throws Autodesk.Revit.Exceptions.OperationCanceledException.</summary>
    internal sealed class PickService
    {
        private const string PromptPickWall = "Pick a wall in a linked model";
        private const string PromptPickElement = "Pick a duct, pipe or cable tray";

        public PickResult PickWall(UIDocument uiDocument)
        {
            Document document = uiDocument.Document;
            Reference reference = uiDocument.Selection.PickObject(ObjectType.LinkedElement, new LinkedWallSelectionFilter(document), PromptPickWall);
            RevitLinkInstance link = (RevitLinkInstance)document.GetElement(reference.ElementId);

            string display = "Wall " + reference.LinkedElementId + " in " + link.Name;
            return new PickResult
            {
                Kind = PickKind.Wall,
                Wall = new WallTarget(link.Id, reference.LinkedElementId, display),
                Display = display
            };
        }

        public PickResult PickMepElement(UIDocument uiDocument)
        {
            Reference reference = uiDocument.Selection.PickObject(ObjectType.Element, new MepCurveSelectionFilter(), PromptPickElement);
            Element element = uiDocument.Document.GetElement(reference);
            string categoryName = element.Category != null ? element.Category.Name : "Element";

            return new PickResult
            {
                Kind = PickKind.MepElement,
                ElementId = element.Id,
                Display = categoryName + " " + element.Id
            };
        }
    }
}
