using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Autodesk.Revit.UI;
using MepWizard.Core;

namespace MepWizard.UI
{
    /// <summary>Draws the ribbon icons in code and updates icon / text / tooltip of the buttons when their state changes.</summary>
    internal static class RibbonIcons
    {
        private static BitmapSource _onLarge, _offLarge, _onSmall, _offSmall;

        // ------------------------------------------------------------ Branch (static)
        public static void ApplyBranch(PushButton button)
        {
            if (button == null) return;
            button.LargeImage = MakeBranchIcon(32);
            button.Image = MakeBranchIcon(16);
            button.ItemText = "Branch";
            button.ToolTip = "Pick a point on a pipe, duct or cable tray and choose the direction and length of a branch.";
        }

        // ------------------------------------------------------------ Gizmo ON / OFF
        public static void ApplyGizmo(PushButton button, bool on)
        {
            if (button == null) return;

            if (_onLarge == null)
            {
                _onLarge = MakeSwitchIcon(true, 32); _offLarge = MakeSwitchIcon(false, 32);
                _onSmall = MakeSwitchIcon(true, 16); _offSmall = MakeSwitchIcon(false, 16);
            }

            button.LargeImage = on ? _onLarge : _offLarge;
            button.Image = on ? _onSmall : _offSmall;
            button.ItemText = on ? "Gizmo\nON" : "Gizmo\nOFF";
            button.ToolTip = on ? "Connector Gizmo is ON - click to turn it off"
                                : "Connector Gizmo is OFF - click to turn it on";
        }

        // ------------------------------------------------------------ Settings (static)
        public static void ApplySettings(PushButton button)
        {
            if (button == null) return;
            button.LargeImage = MakeSettingsIcon(32);
            button.Image = MakeSettingsIcon(16);
            button.ItemText = "Settings";
            button.ToolTip = "MEP Wizard settings (Gizmo, Branch, snapping, appearance).";
        }

        // ================================================================ drawing
        private static SolidColorBrush Solid(byte r, byte g, byte b)
        {
            var br = new SolidColorBrush(System.Windows.Media.Color.FromRgb(r, g, b));
            br.Freeze();
            return br;
        }

        private static BitmapSource Render(DrawingVisual dv, int size)
        {
            var rtb = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        private static Typeface Bold { get { return new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal); } }

        private static BitmapSource MakeSwitchIcon(bool on, int size)
        {
            SolidColorBrush fill = on ? Solid(46, 160, 67) : Solid(205, 60, 60);

            var dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen())
            {
                double c = size / 2.0;
                dc.DrawEllipse(fill, null, new System.Windows.Point(c, c), c - 1, c - 1);
                var ft = new FormattedText(on ? "ON" : "OFF", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                                           Bold, size * (on ? 0.38 : 0.32), Brushes.White, 1.0);
                dc.DrawText(ft, new System.Windows.Point((size - ft.Width) / 2, (size - ft.Height) / 2));
            }
            return Render(dv, size);
        }

        /// <summary>A horizontal pipe with a branch going up and a diamond marker at its end.</summary>
        private static BitmapSource MakeBranchIcon(int size)
        {
            double s = size / 32.0;
            SolidColorBrush pipe = Solid(84, 110, 122);
            SolidColorBrush branch = Solid(38, 166, 154);
            SolidColorBrush marker = Solid(255, 179, 0);

            var dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(pipe, null, new Rect(1 * s, 19 * s, 30 * s, 9 * s), 2 * s, 2 * s);    // main pipe
                dc.DrawRectangle(branch, null, new Rect(12 * s, 8 * s, 8 * s, 12 * s));                       // branch
                var diamond = new StreamGeometry();
                using (StreamGeometryContext g = diamond.Open())
                {
                    g.BeginFigure(new System.Windows.Point(16 * s, 1 * s), true, true);
                    g.LineTo(new System.Windows.Point(22 * s, 6 * s), true, false);
                    g.LineTo(new System.Windows.Point(16 * s, 11 * s), true, false);
                    g.LineTo(new System.Windows.Point(10 * s, 6 * s), true, false);
                }
                diamond.Freeze();
                dc.DrawGeometry(marker, null, diamond);
            }
            return Render(dv, size);
        }

        /// <summary>A gear: body + 8 teeth with a hole in the middle.</summary>
        private static BitmapSource MakeSettingsIcon(int size)
        {
            double c = size / 2.0;
            double r = size * 0.48;
            double tooth = size * 0.17;

            Geometry gear = new EllipseGeometry(new System.Windows.Point(c, c), r * 0.70, r * 0.70);
            for (int i = 0; i < 8; i++)
            {
                var rect = new RectangleGeometry(new Rect(c - tooth / 2, c - r, tooth, r * 0.45), 1, 1)
                {
                    Transform = new RotateTransform(i * 45, c, c)
                };
                gear = Geometry.Combine(gear, rect, GeometryCombineMode.Union, null);
            }
            gear = Geometry.Combine(gear, new EllipseGeometry(new System.Windows.Point(c, c), r * 0.28, r * 0.28),
                                    GeometryCombineMode.Exclude, null);
            gear.Freeze();

            var dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen())
                dc.DrawGeometry(Solid(84, 110, 122), null, gear);
            return Render(dv, size);
        }
    }
}
