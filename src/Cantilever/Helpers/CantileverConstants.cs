namespace Cantilever.Helpers
{
    /// <summary>Names and fixed values (feet unless noted).</summary>
    internal static class CantileverConstants
    {
        /// <summary>Instance parameter of the cantilever family that gets the arm length (name unchanged from the old add-in).</summary>
        public const string ArmLengthParameterName = "U length";

        /// <summary>Shortest arm the old add-in placed (0.45932 ft): shorter arms are set to this.</summary>
        public const double MinArmLengthMillimeters = 140.0;

        /// <summary>A column face closer than the wall face by less than this (10 mm) is flush with the wall: not in the way.</summary>
        public const double ColumnFlushTolerance = 10.0 / 304.8;

        /// <summary>
        /// Lowest cosine of the angle between element and wall used for the arm (about 84 degrees): an element almost square to the
        /// wall would get an endless arm; Max arm length skips such positions anyway.
        /// </summary>
        public const double MinWallAngleCosine = 0.1;

        /// <summary>Default of the Max arm length field (mm).</summary>
        public const string DefaultMaxArmLength = "1000";

        /// <summary>General tolerance for distance maths.</summary>
        public const double LengthTolerance = 1e-6;

        /// <summary>Horizontal length of a unit direction below which an element (or a wall tangent) counts as vertical.</summary>
        public const double VerticalTolerance = 1e-6;
    }
}
