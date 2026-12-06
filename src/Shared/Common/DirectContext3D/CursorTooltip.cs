using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace Kemet.Dc3D
{
    /// <summary>
    /// DirectContext3D draws lines and triangles only - no text. Numbers and hints next to the cursor go in this small
    /// WPF window instead. It is click-through (WS_EX_TRANSPARENT), never takes focus (WS_EX_NOACTIVATE, ShowActivated=false)
    /// and is moved with SetWindowPos, so it can never steal a click or a key from Revit.
    /// Colours here are the only ones outside the Kemet design system on purpose: it is an overlay on the model view, not
    /// a window, and follows the view background (<see cref="Dc3DTheme.IsDark"/>) like the shapes do.
    /// </summary>
    internal sealed class CursorTooltip
    {
        public static readonly CursorTooltip Instance = new CursorTooltip();

        private Window _w;
        private Border _border;
        private TextBlock _main, _sub;
        private IntPtr _hwnd;
        private bool _visible;
        private bool? _lastDark;
        private string _lastMain, _lastSub;
        private int _lastX = int.MinValue, _lastY = int.MinValue;

        /// <summary>Shows / updates the tooltip. screenX / screenY are SCREEN pixels (Cursor position + a small offset).</summary>
        public void Show(string main, string sub, int screenX, int screenY)
        {
            try
            {
                EnsureWindow();
                ApplyTheme();

                if (main != _lastMain || sub != _lastSub)
                {
                    _main.Text = main ?? "";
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
                    Dc3DNative.SetWindowPos(_hwnd, Dc3DNative.HWND_TOPMOST, screenX, screenY, 0, 0,
                                            Dc3DNative.SWP_NOSIZE | Dc3DNative.SWP_NOACTIVATE);
                    _lastX = screenX; _lastY = screenY;
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("[Dc3D] Tooltip.Show: " + ex.Message); }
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
            int ex = Dc3DNative.GetWindowLong(_hwnd, Dc3DNative.GWL_EXSTYLE);
            Dc3DNative.SetWindowLong(_hwnd, Dc3DNative.GWL_EXSTYLE,
                                     ex | Dc3DNative.WS_EX_TRANSPARENT | Dc3DNative.WS_EX_TOOLWINDOW | Dc3DNative.WS_EX_NOACTIVATE);
        }

        private void ApplyTheme()
        {
            if (_lastDark == Dc3DTheme.IsDark) return;
            _lastDark = Dc3DTheme.IsDark;
            bool dark = Dc3DTheme.IsDark;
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
