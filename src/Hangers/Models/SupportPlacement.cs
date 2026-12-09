using Autodesk.Revit.DB;

namespace Hangers.Models
{
    /// <summary>Where and how one support will be placed (the result of the ray casting).</summary>
    internal sealed class SupportPlacement
    {
        /// <summary>Slab face the family is hosted on.</summary>
        public Reference HostFace { get; set; }
        public XYZ Location { get; set; }
        /// <summary>Reference direction of the family instance.</summary>
        public XYZ Direction { get; set; }
        public double DistanceFromSlab { get; set; }
        public double Rod1Reduction { get; set; }
        public double Rod2Reduction { get; set; }
        /// <summary>Double pipes: the sister pipe and its axis-to-axis distance.</summary>
        public SupportTarget Sister { get; set; }
        public double SisterAxisDistance { get; set; }
        /// <summary>The support hangs from a beam, not from the slab.</summary>
        public bool HostIsBeam { get; set; }
    }
}
