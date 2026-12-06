namespace Kemet.Dc3D
{
    /// <summary>
    /// Tunables of the DirectContext3D base. The defaults are the values proven in a production add-in.
    /// Set the fields once at startup (before <see cref="Dc3DEngine.Register"/>); an add-in with a settings
    /// page copies its own values into them.
    /// </summary>
    internal static class Dc3DOptions
    {
        /// <summary>How close (screen pixels) the mouse must be to a shape to hover it.</summary>
        public static double PickRadiusPx = 10;

        /// <summary>
        /// Skip frames whose camera aspect does not match the view size (transitional frames right after a layout
        /// change). Turn it off only if nothing ever shows up (see references/08-pitfalls.md).
        /// </summary>
        public static bool StrictCameraCheck = true;

        /// <summary>"Auto" (reads the Revit view background colour), "Light" or "Dark".</summary>
        public static string ThemeMode = "Auto";

        /// <summary>Relative difference allowed between the camera aspect and the viewport aspect.</summary>
        public const double CameraAspectTolerance = 0.03;

        /// <summary>How many times in a row a skipped frame asks for a new redraw before the camera is accepted anyway.</summary>
        public const int MaxRenderRetries = 5;

        /// <summary>
        /// When Idling has not fired for this long (modal dialog, long command, regeneration) the mouse / keyboard hooks pass
        /// everything through instead of swallowing input that the tool could not process any more.
        /// </summary>
        public const long StaleIdleMs = 600;

        /// <summary>Extra pixels added to <see cref="PickRadiusPx"/> when a click is matched to the last hover.</summary>
        public const int ClickTolerancePx = 4;
    }
}
