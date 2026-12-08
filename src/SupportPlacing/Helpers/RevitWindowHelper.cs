using System;
using System.Runtime.InteropServices;

namespace SupportPlacing.Helpers
{
    /// <summary>
    /// Turns mouse and keyboard input to the Revit main window off and on again. The progress window lets Windows
    /// process messages while a run is working (so it can repaint and react to Cancel); without this the user could
    /// also click into Revit in the middle of the run. The progress window itself stays usable.
    /// </summary>
    internal static class RevitWindowHelper
    {
        public static void SetInputEnabled(IntPtr revitMainWindowHandle, bool isEnabled)
        {
            if (revitMainWindowHandle != IntPtr.Zero) EnableWindow(revitMainWindowHandle, isEnabled);
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnableWindow(IntPtr windowHandle, [MarshalAs(UnmanagedType.Bool)] bool isEnabled);
    }
}
