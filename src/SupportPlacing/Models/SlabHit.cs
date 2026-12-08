using Autodesk.Revit.DB;

namespace SupportPlacing.Models
{
    internal sealed class SlabHit
    {
        public Reference Face { get; set; }
        public XYZ Point { get; set; }
        public double Distance { get; set; }
    }
}
