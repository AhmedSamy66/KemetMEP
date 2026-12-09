using Autodesk.Revit.DB;
using Hangers.Helpers;

namespace Hangers.Models
{
    /// <summary>
    /// Everything the user chose in the dialog. Lengths are in Revit internal units (feet),
    /// slopes are ratios (1 % = 0.01) and degrees are degrees.
    /// </summary>
    public sealed class SupportSettings
    {
        public SupportCategory Category { get; set; }
        /// <summary>Name of the built-in family to place (it is loaded into the project at the start of the run).</summary>
        public string FamilyName { get; set; }

        public bool UseLinkedFile { get; set; }
        public ElementId LinkInstanceId { get; set; }
        public bool SelectedOnly { get; set; }

        /// <summary>Distance of the first / last support from the element ends.</summary>
        public double DistanceFromEnds { get; set; }
        /// <summary>Largest allowed spacing between two supports.</summary>
        public double MaxDistanceBetween { get; set; }

        /// <summary>Elements not longer than this get no support.</summary>
        public double MinLength { get; set; }
        /// <summary>Elements not longer than this get one support in the middle.</summary>
        public double MaxLength { get; set; }

        public bool UseMinDimension { get; set; }
        public bool UseMaxDimension { get; set; }
        public double MinDimension { get; set; }
        public double MaxDimension { get; set; }

        public bool UseMinSlope { get; set; }
        public bool UseMaxSlope { get; set; }
        public double MinSlope { get; set; }
        public double MaxSlope { get; set; }

        public bool UseMinDegree { get; set; }
        public bool UseMaxDegree { get; set; }
        public double MinDegree { get; set; }
        public double MaxDegree { get; set; }

        /// <summary>Double pipes only: furthest sister pipe (surface to surface) still supported together.</summary>
        public double MaxSisterDistance { get; set; }

        public SupportSettings()
        {
            MaxSisterDistance = SupportConstants.DefaultMaxSisterDistanceFeet;
        }
    }
}
