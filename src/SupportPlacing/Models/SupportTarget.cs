using System.Collections.Generic;
using Autodesk.Revit.DB;

namespace SupportPlacing.Models
{
    /// <summary>
    /// One duct / pipe / cable tray, already expressed in HOST coordinates
    /// (elements of a linked model are transformed once, when the target is built).
    /// </summary>
    internal sealed class SupportTarget
    {
        public MEPCurve Curve { get; set; }
        /// <summary>Element id in the document the element lives in (stored in the support's "Element Id" parameter).</summary>
        public int SourceElementId { get; set; }
        public Line CenterLine { get; set; }
        public double Length { get; set; }
        /// <summary>Unit vector start -> end.</summary>
        public XYZ Direction { get; set; }
        /// <summary>Horizontal unit vector perpendicular to the run.</summary>
        public XYZ SideDirection { get; set; }
        public XYZ OppositeSideDirection { get; set; }

        public double Width { get; set; }
        public double Height { get; set; }
        /// <summary>Value compared with the min / max dimension filter.</summary>
        public double FilterDimension { get; set; }
        public double InsulationThickness { get; set; }
        /// <summary>Ducts and pipes: signed slope ratio.</summary>
        public double Slope { get; set; }
        /// <summary>Cable trays: angle to the horizontal in whole degrees.</summary>
        public double SlopeDegrees { get; set; }
        /// <summary>A flat element needs a temporary elevation section to lock its support.</summary>
        public bool IsFlat { get; set; }

        // Pipes
        public double OuterDiameter { get; set; }
        public int LevelKey { get; set; }
        /// <summary>Absolute bottom of the insulated pipe.</summary>
        public double InsulatedBottomZ { get; set; }
        /// <summary>Double pipes: parallel pipes that may share a support with this one.</summary>
        public List<SupportTarget> SisterCandidates { get; set; }

        public SupportTarget()
        {
            SisterCandidates = new List<SupportTarget>();
        }
    }
}
