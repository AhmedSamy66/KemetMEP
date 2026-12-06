using System;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using MepWizard.Config;

namespace MepWizard.Core
{
    /// <summary>Gizmo colours for the current view background (light / dark).</summary>
    internal static class Theme
    {
        public static bool IsDark = true;

        public static readonly ColorWithTransparency[] Ring = new ColorWithTransparency[3];
        public static readonly ColorWithTransparency[] Hover = new ColorWithTransparency[3];
        /// <summary>Colour of the Branch ring and lines.</summary>
        public static ColorWithTransparency BranchLine;
        /// <summary>Colour of the hovered / chosen Branch line and of its preview.</summary>
        public static ColorWithTransparency BranchHover;
        /// <summary>Colours of the pipe size bar as plain R, G, B (it is a WPF window): background, text, accent.</summary>
        public static byte[] BarBackgroundRgb = { 35, 42, 52 };
        public static byte[] BarTextRgb = { 232, 234, 237 };
        public static byte[] BarAccentRgb = { 90, 184, 255 };
        public static ColorWithTransparency Snap;

        static Theme() { Rebuild(); }

        /// <summary>Auto reads the Revit background colour; use "Light" or "Dark" in the settings if it guesses wrong.</summary>
        public static bool Resolve(UIApplication app)
        {
            string t = WizardConfig.General.Theme ?? "Auto";
            if (t.Equals("Dark", StringComparison.OrdinalIgnoreCase)) return true;
            if (t.Equals("Light", StringComparison.OrdinalIgnoreCase)) return false;
            try
            {
                Color bg = app.Application.BackgroundColor;
                double lum = 0.2126 * bg.Red + 0.7152 * bg.Green + 0.0722 * bg.Blue;
                return lum < 128.0;
            }
            catch { return IsDark; }
        }

        public static void Rebuild()
        {
            GeneralSettings cfg = WizardConfig.General;
            string[] src = IsDark ? cfg.DarkRingColors : cfg.LightRingColors;
            byte[][] fallback = IsDark
                ? new[] { new byte[] { 41, 182, 246 }, new byte[] { 240, 98, 146 }, new byte[] { 156, 204, 101 } }
                : new[] { new byte[] { 2, 119, 189 }, new byte[] { 194, 24, 91 }, new byte[] { 85, 139, 47 } };

            for (int i = 0; i < 3; i++)
            {
                byte[] rgb = ParseHex(src != null && i < src.Length ? src[i] : null, fallback[i]);
                Ring[i] = new ColorWithTransparency(rgb[0], rgb[1], rgb[2], 0);
                byte[] hv = Highlight(rgb, IsDark);
                Hover[i] = new ColorWithTransparency(hv[0], hv[1], hv[2], 0);
            }

            BranchSettings branch = WizardConfig.Branch;
            byte[] line = IsDark
                ? ParseHex(branch.LineColorDark, new byte[] { 170, 170, 170 })
                : ParseHex(branch.LineColorLight, new byte[] { 90, 90, 90 });
            BranchLine = new ColorWithTransparency(line[0], line[1], line[2], 0);

            byte[] hot = IsDark
                ? ParseHex(branch.HighlightColorDark, new byte[] { 124, 214, 255 })
                : ParseHex(branch.HighlightColorLight, new byte[] { 0, 81, 130 });
            BranchHover = new ColorWithTransparency(hot[0], hot[1], hot[2], 0);

            BarBackgroundRgb = ParseHex(IsDark ? branch.BarBackgroundDark : branch.BarBackgroundLight,
                                        IsDark ? new byte[] { 35, 42, 52 } : new byte[] { 255, 255, 255 });
            BarTextRgb = ParseHex(IsDark ? branch.BarTextDark : branch.BarTextLight,
                                  IsDark ? new byte[] { 232, 234, 237 } : new byte[] { 31, 35, 40 });
            BarAccentRgb = ParseHex(IsDark ? branch.BarAccentDark : branch.BarAccentLight,
                                    IsDark ? new byte[] { 90, 184, 255 } : new byte[] { 10, 108, 189 });
            Snap = IsDark ? new ColorWithTransparency(255, 213, 79, 0) : new ColorWithTransparency(230, 81, 0, 0);
        }

        // ------------------------------------------------------------ helpers
        private static byte[] ParseHex(string hex, byte[] fallback)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(hex)) return fallback;
                hex = hex.Trim().TrimStart('#');
                if (hex.Length != 6) return fallback;
                return new[]
                {
                    Convert.ToByte(hex.Substring(0, 2), 16),
                    Convert.ToByte(hex.Substring(2, 2), 16),
                    Convert.ToByte(hex.Substring(4, 2), 16)
                };
            }
            catch { return fallback; }
        }

        /// <summary>
        /// Hover colour is close to the ring colour: lighter and a bit more saturated on dark backgrounds,
        /// darker and a bit more saturated on light backgrounds (more contrast either way).
        /// </summary>
        private static byte[] Highlight(byte[] rgb, bool dark)
        {
            double h, s, l;
            RgbToHsl(rgb[0], rgb[1], rgb[2], out h, out s, out l);
            if (dark) l = Math.Min(0.88, l + 0.18);
            else l = Math.Max(0.15, l - 0.12);
            s = Math.Min(1.0, s + 0.10);
            return HslToRgb(h, s, l);
        }

        private static void RgbToHsl(double r, double g, double b, out double h, out double s, out double l)
        {
            r /= 255; g /= 255; b /= 255;
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            l = (max + min) / 2;
            if (Math.Abs(max - min) < 1e-9) { h = s = 0; return; }
            double d = max - min;
            s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
            if (max == r) h = (g - b) / d + (g < b ? 6 : 0);
            else if (max == g) h = (b - r) / d + 2;
            else h = (r - g) / d + 4;
            h /= 6;
        }

        private static byte[] HslToRgb(double h, double s, double l)
        {
            double r, g, b;
            if (s < 1e-9) r = g = b = l;
            else
            {
                double q = l < 0.5 ? l * (1 + s) : l + s - l * s;
                double p = 2 * l - q;
                r = HueToRgb(p, q, h + 1.0 / 3);
                g = HueToRgb(p, q, h);
                b = HueToRgb(p, q, h - 1.0 / 3);
            }
            return new[] { (byte)Math.Round(r * 255), (byte)Math.Round(g * 255), (byte)Math.Round(b * 255) };
        }

        private static double HueToRgb(double p, double q, double t)
        {
            if (t < 0) t += 1;
            if (t > 1) t -= 1;
            if (t < 1.0 / 6) return p + (q - p) * 6 * t;
            if (t < 0.5) return q;
            if (t < 2.0 / 3) return p + (q - p) * (2.0 / 3 - t) * 6;
            return p;
        }
    }
}
