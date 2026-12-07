using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace MepWizard.Core
{
    /// <summary>
    /// Small click-through, non-activating window next to the cursor that shows the current length.
    /// Deliberate exception to the Kemet design system: this is an overlay on the Revit view, so its colours follow the view
    /// background (light / dark), not the window theme.
    /// </summary>
    internal sealed class LengthTooltip
    {
        public static readonly LengthTooltip Instance = new LengthTooltip();

        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TRANSPARENT = 0x20;
        private const int WS_EX_TOOLWINDOW = 0x80;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const uint SWP_NOSIZE = 0x1, SWP_NOACTIVATE = 0x10;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        private Window _w;
        private Border _border;
        private TextBlock _main, _sub;
        private IntPtr _hwnd;
        private bool _visible;
        private bool? _lastDark;
        private string _lastMain, _lastSub;
        private int _lastX = int.MinValue, _lastY = int.MinValue;

        public void Show(string main, string sub, int screenX, int screenY)
        {
            try
            {
                EnsureWindow();
                ApplyTheme();

                if (main != _lastMain || sub != _lastSub)
                {
                    _main.Text = main;
                    _sub.Text = sub ?? "";
                    _sub.Visibility = string.IsNullOrEmpty(sub) ? Visibility.Collapsed : Visibility.Visible;
                    _lastMain = main; _lastSub = sub;
                }

                if (!_visible)
                {
                    _w.Show();
                    _visible = true;
                    _lastX = _lastY = int.MinValue;
                }

                if (screenX != _lastX || screenY != _lastY)
                {
                    Native.SetWindowPos(_hwnd, HWND_TOPMOST, screenX, screenY, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE);
                    _lastX = screenX; _lastY = screenY;
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("[MepWizard] Tooltip.Show: " + ex.Message); }
        }

        public void Hide()
        {
            if (!_visible || _w == null) return;
            try { _w.Hide(); } catch { }
            _visible = false;
        }

        public void Close()
        {
            try { if (_w != null) _w.Close(); } catch { }
            _w = null; _visible = false;
        }

        private void EnsureWindow()
        {
            if (_w != null) return;

            _main = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold };
            _sub = new TextBlock { FontSize = 11, Margin = new Thickness(0, 2, 0, 0), Opacity = 0.85 };
            var panel = new StackPanel();
            panel.Children.Add(_main);
            panel.Children.Add(_sub);

            _border = new Border
            {
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(9, 5, 9, 6),
                BorderThickness = new Thickness(1),
                Child = panel
            };

            _w = new Window
            {
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                ShowInTaskbar = false,
                ShowActivated = false,
                Topmost = true,
                ResizeMode = ResizeMode.NoResize,
                SizeToContent = SizeToContent.WidthAndHeight,
                Content = _border
            };

            _hwnd = new WindowInteropHelper(_w).EnsureHandle();
            int ex = Native.GetWindowLong(_hwnd, GWL_EXSTYLE);
            Native.SetWindowLong(_hwnd, GWL_EXSTYLE, ex | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
        }

        private void ApplyTheme()
        {
            if (_lastDark == Theme.IsDark) return;
            _lastDark = Theme.IsDark;
            bool dark = Theme.IsDark;
            _border.Background = new SolidColorBrush(dark ? System.Windows.Media.Color.FromArgb(235, 32, 38, 48)
                                                          : System.Windows.Media.Color.FromArgb(240, 252, 252, 252));
            _border.BorderBrush = new SolidColorBrush(dark ? System.Windows.Media.Color.FromRgb(90, 100, 115)
                                                           : System.Windows.Media.Color.FromRgb(170, 170, 170));
            var fg = new SolidColorBrush(dark ? System.Windows.Media.Color.FromRgb(240, 240, 240)
                                              : System.Windows.Media.Color.FromRgb(30, 30, 30));
            _main.Foreground = fg;
            _sub.Foreground = fg;
        }
    }
}
