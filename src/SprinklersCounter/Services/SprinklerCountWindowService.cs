using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Autodesk.Revit.UI;
using SprinklersCounter.Models;
using SprinklersCounter.UI.ViewModels;
using SprinklersCounter.UI.Views;

namespace SprinklersCounter.Services
{
    /// <summary>
    /// Owns the ONE result window. It is modeless, so it stays open while the user works in Revit: a new result goes into the same window,
    /// and starting the tool again while it is open only brings it to the front.
    /// </summary>
    internal static class SprinklerCountWindowService
    {
        private const string ErrorDialogTitle = "Sprinklers counter";

        private static SprinklerCountWindow _window;

        /// <summary>True when the window is open (it was brought to the front, nothing else should start).</summary>
        public static bool TryBringToFront()
        {
            if (_window == null) return false;

            if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
            _window.Activate();
            return true;
        }

        /// <summary>Shows the result in the open window, or opens the window when there is none.</summary>
        public static void ShowResult(SprinklerCountResult result, IntPtr revitWindowHandle, Action selectSprinklers, Action countAnother)
        {
            var viewModel = new SprinklerCountViewModel(result, selectSprinklers, countAnother);

            if (_window == null)
            {
                _window = new SprinklerCountWindow(viewModel, revitWindowHandle);
                _window.Closed += (sender, args) => _window = null;
                _window.Show();
            }
            else
            {
                _window.SetViewModel(viewModel);
            }

            _window.Activate();
        }

        /// <summary>Something the user has to know (or fix): inline in the open window, as in every window of the tab; a TaskDialog only when no window is open.</summary>
        public static void ShowError(string message)
        {
            SprinklerCountViewModel viewModel = _window != null ? _window.DataContext as SprinklerCountViewModel : null;
            if (viewModel != null)
            {
                viewModel.ShowError(message);
                _window.Activate();
            }
            else
            {
                TaskDialog.Show(ErrorDialogTitle, message);
            }
        }

        public static void Close()
        {
            if (_window != null) _window.Close();
        }

        /// <summary>
        /// Is this SCREEN point on the window? The DirectContext3D engine must not treat hover and clicks under the window as clicks
        /// on the arrows (registered once with Dc3DEngine.AddMouseBlocker).
        /// </summary>
        public static bool ContainsScreenPoint(int x, int y)
        {
            SprinklerCountWindow window = _window;
            if (window == null || !window.IsVisible) return false;

            IntPtr handle = new WindowInteropHelper(window).Handle;
            NativeRect rect;
            if (handle == IntPtr.Zero || !GetWindowRect(handle, out rect)) return false;

            return x >= rect.Left && x < rect.Right && y >= rect.Top && y < rect.Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr hWnd, out NativeRect rect);
    }
}
