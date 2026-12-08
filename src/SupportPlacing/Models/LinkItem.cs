using Autodesk.Revit.DB;

namespace SupportPlacing.Models
{
    /// <summary>A loaded Revit link shown in the dialog's list.</summary>
    public sealed class LinkItem
    {
        public ElementId Id { get; set; }
        public string Display { get; set; }
    }
}
