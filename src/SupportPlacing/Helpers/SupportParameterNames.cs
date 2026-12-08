namespace SupportPlacing.Helpers
{
    /// <summary>
    /// Parameter names the support families must expose. The names (including the "slap" spelling)
    /// are exactly the ones the old add-in used, so existing families keep working.
    /// </summary>
    internal static class SupportParameterNames
    {
        // Common
        public const string DistanceFromSlab = "distance from slap";
        public const string Rod1 = "rod1";
        public const string Rod2 = "rod2";
        public const string SourceElementId = "Element Id";
        public const string InsulationThickness = "insulation thickness";

        // Ducts and cable trays
        public const string InnerClearance = "Inner Clearance";   // type parameter
        public const string IsDuct = "IsDuct";
        public const string DuctWidth = "duct width";
        public const string DuctHeight = "duct height";
        public const string Slope = "slope";
        public const string Degree = "degree";

        // Single pipes
        public const string PipeDiameter = "pipe diameter";
        public const string PipeOutsideDiameter = "pipe outside diameter";

        // Double pipes
        public const string RodClearance = "rod clearance";            // type parameter
        public const string RoundRodClearance = "round rod clearance"; // type parameter
        public const string DistanceToPipe2 = "distanceToPipe2";
        public const string Insulation1 = "insulation1";
        public const string Insulation2 = "insulation2";
        public const string PipeDiameter1 = "pipe dia1";
        public const string PipeDiameter2 = "pipe dia2";
    }
}
