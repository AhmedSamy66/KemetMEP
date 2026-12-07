using System;
using System.Globalization;

namespace MepWizard.UI.ViewModels
{
    /// <summary>Text form of the values typed in the settings window (numbers with . or , and #RRGGBB colours).</summary>
    internal static class SettingValueText
    {
        private const string NumberFormat = "0.##";
        private const int HexColorDigits = 6;

        public static string FormatNumber(double value)
        {
            return value.ToString(NumberFormat, CultureInfo.InvariantCulture);
        }

        public static bool TryParseNumber(string text, out double value)
        {
            text = (text ?? string.Empty).Trim().Replace(',', '.');
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                   && !double.IsNaN(value) && !double.IsInfinity(value);
        }

        /// <summary>Accepts "RRGGBB" or "#RRGGBB" (any case) and returns "#RRGGBB" in upper case.</summary>
        public static bool TryNormalizeColor(string text, out string hex)
        {
            hex = null;
            if (string.IsNullOrWhiteSpace(text)) return false;

            string digits = text.Trim().TrimStart('#');
            if (digits.Length != HexColorDigits) return false;

            foreach (char c in digits)
            {
                if (!Uri.IsHexDigit(c)) return false;
            }

            hex = "#" + digits.ToUpperInvariant();
            return true;
        }
    }
}
