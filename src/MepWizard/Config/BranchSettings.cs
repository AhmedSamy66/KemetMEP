namespace MepWizard.Config
{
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
