using Autodesk.Revit.DB;

namespace Hangers.Models
{
    internal sealed class SlabHit
    {
        public Reference Face { get; set; }
        public XYZ Point { get; set; }
        public double Distance { get; set; }
        /// <summary>The ray stopped at a beam (Structural Framing) under the slab.</summary>
        public bool IsBeam { get; set; }
    }
}
