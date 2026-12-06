using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using SprinklersCounter.Helpers;
using SprinklersCounter.Models;

namespace SprinklersCounter.Services
{
    /// <summary>Asks the user to click a pipe of the fire protection network.</summary>
    internal sealed class PipePickService
    {
        private const string PickPrompt = "Pick a pipe of the fire protection network (Esc to finish)";

        /// <summary>Throws OperationCanceledException when the user presses Esc.</summary>
        public PipePick PickPipe(UIDocument uiDocument)
        {
            Reference reference = uiDocument.Selection.PickObject(ObjectType.Element, new PipeSelectionFilter(), PickPrompt);
            MEPCurve pipe = (MEPCurve)uiDocument.Document.GetElement(reference);
            return new PipePick(pipe, PipeCurveHelper.TryGetPickPoint(reference));
        }
    }
}
