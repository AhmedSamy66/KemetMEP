using Autodesk.Revit.DB;

namespace Cantilever.Models
{
    /// <summary>The checked values of the dialog for one run. Lengths in feet (Revit internal units).</summary>
    public sealed class CantileverSettings
    {
        public ElementId SymbolId { get; set; }

        /// <summary>Elements not longer than this get no support.</summary>
        public double MinLength { get; set; }

        /// <summary>Elements not longer than this get one support in the middle.</summary>
        public double MaxLength { get; set; }

        /// <summary>Distance of the first and the last support from the element ends.</summary>
        public double DistanceFromEnds { get; set; }

        /// <summary>Largest distance between two supports.</summary>
        public double MaxSpacing { get; set; }
    }
}
