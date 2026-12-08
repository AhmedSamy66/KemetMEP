using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using KemetKit;

namespace Cantilever.Helpers
{
    /// <summary>The window belongs to the project it was opened for: both handlers refuse to work while another project is active.</summary>
    internal static class WindowDocumentHelper
    {
        public static UIDocument GetWindowDocument(UIApplication application, Document windowDocument)
        {
            if (!windowDocument.IsValidObject)
                throw new UserFacingException("The project this window was opened for is closed. Close the window.");

            UIDocument uiDocument = application.ActiveUIDocument;
            if (uiDocument == null || !uiDocument.Document.Equals(windowDocument))
                throw new UserFacingException("This window belongs to \"" + windowDocument.Title
                    + "\". Switch back to it, or close the window and click Cantilever in the active project.");

            return uiDocument;
        }
    }
}
