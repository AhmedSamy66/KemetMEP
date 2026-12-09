namespace Cantilever.Models
{
    /// <summary>The checked values of the dialog for one run. Lengths in feet (Revit internal units).</summary>
    public sealed class CantileverSettings
    {
        /// <summary>Name of the built-in family to place (it is loaded into the project at the start of the run).</summary>
        public string FamilyName { get; set; }

        /// <summary>Elements not longer than this get no support.</summary>
        public double MinLength { get; set; }

        /// <summary>Elements not longer than this get one support in the middle.</summary>
        public double MaxLength { get; set; }

        /// <summary>Distance of the first and the last support from the element ends.</summary>
        public double DistanceFromEnds { get; set; }

        /// <summary>Largest distance between two supports.</summary>
        public double MaxSpacing { get; set; }

        /// <summary>Longest arm placed: a wall farther than this is skipped (old: no limit).</summary>
        public double MaxArmLength { get; set; }
    }
}
