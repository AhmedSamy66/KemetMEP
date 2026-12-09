using System;

namespace Hangers.Helpers
{
    /// <summary>Named tolerances and fixed values (feet unless noted).</summary>
    internal static class SupportConstants
    {
        /// <summary>Furthest sister pipe (surface to surface) that is supported together: 4 ft = 1219 mm, as in the old add-in.</summary>
        public const double DefaultMaxSisterDistanceFeet = 4.0;

        /// <summary>Shorter centre lines can not be turned into a Revit line.</summary>
        public const double MinLineLength = 1e-3;
        /// <summary>Horizontal length of the direction vector below which a run is treated as vertical.</summary>
        public const double VerticalRunTolerance = 1e-6;
        /// <summary>General tolerance for distance maths.</summary>
        public const double LengthTolerance = 1e-6;
        /// <summary>cos(0.5 degree): two pipes whose directions are closer than this are "parallel".</summary>
        public const double ParallelCosine = 0.99996192;
        /// <summary>
        /// Two pipes share a support where their insulated bottoms, measured straight across at the support, differ less than this
        /// (5 mm): the trapeze sits under both.
        /// </summary>
        public const double SisterBottomTolerance = 5.0 / 304.8;
        /// <summary>Allowed difference between the stored and the recomputed distance to the slab.</summary>
        public const double SlabDistanceTolerance = 0.002;
        /// <summary>How far (in plan) an existing support may be from the element axis (~3 mm).</summary>
        public const double PlanPositionTolerance = 0.01;
        /// <summary>Allowed difference between a family parameter and the element value.</summary>
        public const double ParameterTolerance = 1e-6;
        /// <summary>Slopes smaller than this count as flat.</summary>
        public const double FlatSlopeTolerance = 1e-9;

        public const double RadiansPerDegree = Math.PI / 180.0;
        public const double DegreesPerRadian = 180.0 / Math.PI;

        /// <summary>The temporary elevation section is this much larger than the element (fraction).</summary>
        public const double SectionMarginRatio = 0.05;

        /// <summary>The geometry reference of the family's line ends with "3:LINEAR" (8 characters).</summary>
        public const int LineReferenceSuffixLength = 8;
        public const string SurfaceReferenceSuffix = ":SURFACE";
        public const string SecondSurfaceReferenceSuffix = "49:SURFACE";
    }
}
