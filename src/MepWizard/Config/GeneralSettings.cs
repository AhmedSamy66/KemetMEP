namespace MepWizard.Config
{
    /// <summary>Options shared by the Gizmo and Branch tools.</summary>
    public sealed class GeneralSettings
    {
        // ---- length
        public double DefaultLengthMm { get; set; } = 1000;
        public double MinLengthMm { get; set; } = 10;

        // ---- mode
        /// <summary>false = Normal mode, true = Drain mode (pipes). Shared by the Gizmo and Branch tools.</summary>
        public bool DrainMode { get; set; } = false;

        // ---- interaction
        public double PickRadiusPx { get; set; } = 10;

        // ---- snapping
        public bool SnapToGrid { get; set; } = true;
        public double GridSnapMm { get; set; } = 50;
        public bool SnapToElements { get; set; } = true;
        public double ElementSnapPx { get; set; } = 12;
        /// <summary>Only element ends closer than this to the direction line are considered (metres).</summary>
        public double ElementSnapLateralM { get; set; } = 10;

        // ---- appearance
        /// <summary>Auto = from the Revit view background | Light | Dark</summary>
        public string Theme { get; set; } = "Auto";
        /// <summary>Three ring colours: cross-section circle, vertical half ring, horizontal half ring.</summary>
        public string[] DarkRingColors { get; set; } = DefaultDarkColors();
        public string[] LightRingColors { get; set; } = DefaultLightColors();

        // ---- advanced
        /// <summary>
        /// Skip frames whose camera aspect does not match the view (transitional frames after layout changes).
        /// Turn off if the gizmo never shows up.
        /// </summary>
        public bool StrictCameraCheck { get; set; } = true;

        public static string[] DefaultDarkColors() { return new[] { "#29B6F6", "#F06292", "#9CCC65" }; }
        public static string[] DefaultLightColors() { return new[] { "#0277BD", "#C2185B", "#558B2F" }; }
    }
}
