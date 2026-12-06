namespace MepWizard.Config
{
    /// <summary>Everything that is persisted to %APPDATA%\MepWizard\settings.xml.</summary>
    public sealed class WizardSettings
    {
        public int Version { get; set; } = 1;
        public GeneralSettings General { get; set; } = new GeneralSettings();
        public GizmoSettings Gizmo { get; set; } = new GizmoSettings();
        public BranchSettings Branch { get; set; } = new BranchSettings();
    }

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

    /// <summary>Options that only affect the radial branch gizmo.</summary>
    public sealed class BranchSettings
    {
        /// <summary>Ring radius = RingScale x element radius.</summary>
        public double RingScale { get; set; } = 1.25;
        /// <summary>Length of every spoke = SpokeLengthDiameters x element diameter.</summary>
        public double SpokeLengthDiameters { get; set; } = 2.0;
        /// <summary>Smallest ring radius on screen (pixels) so hovering stays possible on small elements.</summary>
        public double MinRingPx { get; set; } = 14;
        /// <summary>Line thickness on screen (pixels).</summary>
        public double LinePx { get; set; } = 1.5;
        public bool SelectNewElement { get; set; } = true;

        /// <summary>
        /// Drain mode: the slope (percent, 1 = 1 %) the sloped lines start with. It can be changed for a single branch in the
        /// size bar. The Branch does not use the Gizmo's drain slope (General settings).
        /// </summary>
        public double DefaultDrainSlopePercent { get; set; } = 1.0;

        /// <summary>
        /// Pipes: show the size bar at the top of the view with the pipe size and every smaller size of its segment.
        /// The drop-down, + / - or the mouse wheel over the bar choose the size of the new branch.
        /// </summary>
        public bool ShowSizePicker { get; set; } = true;

        /// <summary>Colour of the ring and the lines on dark / light view backgrounds (#RRGGBB).</summary>
        public string LineColorDark { get; set; } = "#AAAAAA";
        public string LineColorLight { get; set; } = "#5A5A5A";

        /// <summary>Colour of the hovered / chosen line and of the preview, on dark / light view backgrounds (#RRGGBB).</summary>
        public string HighlightColorDark { get; set; } = "#7CD6FF";
        public string HighlightColorLight { get; set; } = "#005182";

        /// <summary>Colours of the pipe size bar on dark / light view backgrounds (#RRGGBB).</summary>
        public string BarBackgroundDark { get; set; } = "#232A34";
        public string BarTextDark { get; set; } = "#E8EAED";
        public string BarAccentDark { get; set; } = "#5AB8FF";
        public string BarBackgroundLight { get; set; } = "#FFFFFF";
        public string BarTextLight { get; set; } = "#1F2328";
        public string BarAccentLight { get; set; } = "#0A6CBD";

        /// <summary>
        /// Select the element the Branch point was picked on. Revit orbits (Shift + middle-drag) around the selected
        /// element, so the 3D view then pivots around it instead of around the centre of the whole model.
        /// </summary>
        public bool SelectPickedElement { get; set; } = true;
    }
}
