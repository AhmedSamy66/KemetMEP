using System;
using System.Runtime.InteropServices;

namespace KemetKit
{
    /// <summary>
    /// Runs a long piece of Revit work (inside an ExternalEvent handler) with the <see cref="ProgressWindow"/>, the same way in every add-in.
    /// The progress window lets Windows process messages while the run works (so it can repaint and react to Cancel); Revit's main
    /// window is disabled meanwhile, otherwise the user could click into the model while a transaction is open.
    /// </summary>
    internal static class ProgressRun
    {
        /// <param name="title">Window title: the add-in's name.</param>
        /// <param name="itemName">What one step is, for the title line ("Element" gives "Element 3 of 20").</param>
        public static T Run<T>(IntPtr revitMainWindowHandle, string title, string itemName, Func<IProgressReporter, T> work)
        {
            ProgressWindow progress = new ProgressWindow(title, itemName, revitMainWindowHandle);
            progress.Show();
            SetRevitInputEnabled(revitMainWindowHandle, false);
            try
            {
                return work(progress);
            }
            finally
            {
                // Revit first, then close: closing an owned window while its owner is disabled would send the focus to another application.
                SetRevitInputEnabled(revitMainWindowHandle, true);
                progress.CloseWhenDone();
            }
        }

        private static void SetRevitInputEnabled(IntPtr revitMainWindowHandle, bool isEnabled)
        {
            if (revitMainWindowHandle != IntPtr.Zero) EnableWindow(revitMainWindowHandle, isEnabled);
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnableWindow(IntPtr windowHandle, [MarshalAs(UnmanagedType.Bool)] bool isEnabled);
    }
}
