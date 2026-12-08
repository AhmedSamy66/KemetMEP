using Autodesk.Revit.DB;

namespace Hangers.Models
{
    /// <summary>A family type shown in the dialog's list.</summary>
    public sealed class FamilyItem
    {
        public ElementId Id { get; set; }
        public string Display { get; set; }
    }
}
