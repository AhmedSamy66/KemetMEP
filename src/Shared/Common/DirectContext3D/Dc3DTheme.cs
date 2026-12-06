using System;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace Kemet.Dc3D
{
    /// <summary>
    /// Light / Dark awareness of the drawn shapes. DirectContext3D draws on top of the view background, so colours that read
    /// well on a dark background disappear on a light one: define every colour as a (dark, light) pair and pick with
    /// <see cref="Pick"/> at draw time (or rebuild cached colours in a <see cref="Changed"/> handler).
    /// </summary>
    internal static class Dc3DTheme
    {
        /// <summary>True when the view background is dark. Updated by the engine on every idle (see <see cref="Update"/>).</summary>
        public static bool IsDark = true;

        /// <summary>Raised (from Idling) after <see cref="IsDark"/> flipped. The engine also requests a redraw.</summary>
        public static event Action Changed;

        /// <summary>Auto reads the Revit background colour; "Light" / "Dark" in <see cref="Dc3DOptions.ThemeMode"/> force it.</summary>
        public static bool Resolve(UIApplication app)
        {
            string t = Dc3DOptions.ThemeMode ?? "Auto";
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

        /// <summary>Re-reads the background. Returns true when the theme changed (and raises <see cref="Changed"/>).</summary>
        public static bool Update(UIApplication app)
        {
            bool dark = Resolve(app);
            if (dark == IsDark) return false;
            IsDark = dark;
            Action handler = Changed;
            if (handler != null) handler();
            return true;
        }

        // ------------------------------------------------------------ colour helpers
        public static ColorWithTransparency Rgb(byte r, byte g, byte b)
        {
            return new ColorWithTransparency(r, g, b, 0);
        }

        /// <summary>Transparency 0 = opaque ... 255 = invisible. Transparent geometry also needs UseInTransparentPass (see rendering reference).</summary>
        public static ColorWithTransparency Rgb(byte r, byte g, byte b, uint transparency)
        {
            return new ColorWithTransparency(r, g, b, transparency);
        }

        /// <summary>The colour for the current theme: <c>Dc3DTheme.Pick(dark, light)</c>.</summary>
        public static ColorWithTransparency Pick(ColorWithTransparency dark, ColorWithTransparency light)
        {
            return IsDark ? dark : light;
        }

        /// <summary>"#RRGGBB" (or "RRGGBB") to bytes; the fallback is returned for anything else.</summary>
        public static byte[] ParseHex(string hex, byte[] fallback)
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

        public static ColorWithTransparency FromHex(string hex, byte[] fallbackRgb)
        {
            byte[] c = ParseHex(hex, fallbackRgb);
            return new ColorWithTransparency(c[0], c[1], c[2], 0);
        }

        /// <summary>
        /// Hover colour close to the base colour: lighter and a bit more saturated on dark backgrounds, darker and a bit more
        /// saturated on light backgrounds (more contrast either way).
        /// </summary>
        public static ColorWithTransparency Highlighted(byte r, byte g, byte b)
        {
            byte[] rgb = Highlight(new[] { r, g, b }, IsDark);
            return new ColorWithTransparency(rgb[0], rgb[1], rgb[2], 0);
        }

        public static byte[] Highlight(byte[] rgb, bool dark)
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
