namespace Cantilever.Helpers
{
    /// <summary>Names and fixed values (feet unless noted).</summary>
    internal static class CantileverConstants
    {
        /// <summary>Instance parameter of the cantilever family that gets the arm length (name unchanged from the old add-in).</summary>
        public const string ArmLengthParameterName = "U length";

        /// <summary>Shortest arm the old add-in placed (0.45932 ft): shorter arms are set to this.</summary>
        public const double MinArmLengthMillimeters = 140.0;

        /// <summary>General tolerance for distance maths.</summary>
        public const double LengthTolerance = 1e-6;

        /// <summary>Horizontal length of a unit direction below which an element (or a wall tangent) counts as vertical.</summary>
        public const double VerticalTolerance = 1e-6;
    }
}
