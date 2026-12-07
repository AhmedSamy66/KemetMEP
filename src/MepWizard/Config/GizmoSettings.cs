namespace MepWizard.Config
{
    /// <summary>Options that only affect the angle gizmo shown at free connectors.</summary>
    public sealed class GizmoSettings
    {
        /// <summary>Whether the Gizmo is ON when Revit starts. The ribbon button still switches it during the session.</summary>
        public bool EnabledAtStartup { get; set; } = true;

        /// <summary>
        /// Drain mode: the slope (percent, 1 = 1 %) of the horizontal directions when it cannot be inherited from a pipe on
        /// the same run (the Gizmo takes the slope of the nearest pipe with a real drain slope). Not used by the Branch.
        /// </summary>
        public double DefaultDrainSlopePercent { get; set; } = 1.0;

        public double GizmoRadiusPx { get; set; } = 90;
        public double AngleStepDeg { get; set; } = 45;
        public double MajorStepDeg { get; set; } = 45;
        public bool SelectNewElement { get; set; } = true;

        /// <summary>
        /// Drain mode: show only the half of the gizmo that matches the slope of the pipe (upper half at the high end,
        /// lower half at the low end). Does not affect vertical or flat pipes.
        /// </summary>
        public bool RespectDrainSlope { get; set; } = true;
    }
}
