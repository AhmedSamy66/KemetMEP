using Autodesk.Revit.DB;

namespace SprinklersCounter.Helpers
{
    /// <summary>Tells open projects apart. ElementIds repeat from one project to another, so an id is only meaningful with its project.</summary>
    internal static class DocumentIdentity
    {
        /// <summary>The project's information element id (it survives Save As); the title when the document has none.</summary>
        public static string Of(Document document)
        {
            if (document == null) return string.Empty;

            ProjectInfo information = document.ProjectInformation;
            return information != null ? information.UniqueId : document.Title;
        }
    }
}
