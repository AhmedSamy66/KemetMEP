using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MEPPanel.Infrastructure;

namespace MEPPanel.Ribbon
{
    /// <summary>
    /// Loads ribbon icons. Lookup order: PNG embedded in the DLL (Resources\*.png) -> PNG next to the DLL
    /// (Resources\ folder) -> a generated letter tile. A missing icon therefore never breaks the ribbon.
    /// </summary>
    internal static class IconProvider
    {
        private const string ResourcePrefix = "MEPPanel.Resources.";

        private static readonly Assembly Asm = typeof(IconProvider).Assembly;
        private static readonly Dictionary<string, ImageSource> Cache =
            new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> LoggedMissing =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static readonly Color[] Palette =
        {
            Color.FromRgb(0x2E, 0x7D, 0x9A), Color.FromRgb(0x3F, 0x8F, 0x5B), Color.FromRgb(0xC2, 0x6A, 0x2B),
            Color.FromRgb(0x7B, 0x5C, 0xA8), Color.FromRgb(0xB0, 0x3A, 0x48), Color.FromRgb(0x4A, 0x6F, 0xA5),
        };

        private static string[] _resourceNames;

        public static ImageSource Get(string fileName, string label)
        {
            ImageSource icon = Load(fileName);
            if (icon != null)
                return icon;

            if (!string.IsNullOrEmpty(fileName) && LoggedMissing.Add(fileName))
                Log.Info("Icon '" + fileName + "' not found - using a generated placeholder.");

            return CreatePlaceholder(label);
        }

        private static ImageSource Load(string fileName)
        {
            if (string.IsNullOrEmpty(fileName))
                return null;

            ImageSource cached;
            if (Cache.TryGetValue(fileName, out cached))
                return cached;

            ImageSource icon = null;
            try
            {
                icon = FromEmbedded(fileName) ?? FromDisk(fileName);
            }
            catch (Exception ex)
            {
                Log.Error("Could not load icon '" + fileName + "'", ex);
            }

            if (icon != null)
                Cache[fileName] = icon;
            return icon;
        }

        private static ImageSource FromEmbedded(string fileName)
        {
            if (_resourceNames == null)
                _resourceNames = Asm.GetManifestResourceNames();

            string name =
                _resourceNames.FirstOrDefault(n => n.Equals(ResourcePrefix + fileName, StringComparison.OrdinalIgnoreCase))
                ?? _resourceNames.FirstOrDefault(n => n.EndsWith("." + fileName, StringComparison.OrdinalIgnoreCase));
            if (name == null)
                return null;

            using (Stream stream = Asm.GetManifestResourceStream(name))
            {
                return stream == null ? null : Decode(stream);
            }
        }

        private static ImageSource FromDisk(string fileName)
        {
            string dir = Path.GetDirectoryName(Asm.Location);
            if (string.IsNullOrEmpty(dir))
                return null;

            string path = Path.Combine(dir, "Resources", fileName);
            if (!File.Exists(path))
                return null;

            using (FileStream stream = File.OpenRead(path))
            {
                return Decode(stream);
            }
        }

        private static ImageSource Decode(Stream stream)
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad; // read it all now, so the stream can be closed
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }

        private static ImageSource CreatePlaceholder(string label)
        {
            try
            {
                string text = (label ?? "?").Replace("\r", " ").Replace("\n", " ").Trim();
                string letter = text.Length > 0 ? text.Substring(0, 1).ToUpperInvariant() : "?";
                Color color = Palette[(StableHash(text) & 0x7FFFFFFF) % Palette.Length];
                const int size = 32;

                var visual = new DrawingVisual();
                using (DrawingContext dc = visual.RenderOpen())
                {
                    dc.DrawRoundedRectangle(new SolidColorBrush(color), null, new Rect(1, 1, size - 2, size - 2), 6, 6);

                    var formatted = new FormattedText(letter, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                        new Typeface("Segoe UI"), 18, Brushes.White, 1.0);
                    dc.DrawText(formatted, new Point((size - formatted.Width) / 2, (size - formatted.Height) / 2));
                }

                var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(visual);
                bitmap.Freeze();
                return bitmap;
            }
            catch
            {
                return null; // a button without an icon is still a working button
            }
        }

        private static int StableHash(string text)
        {
            unchecked
            {
                int hash = 17;
                foreach (char c in text)
                    hash = hash * 31 + c;
                return hash;
            }
        }
    }
}
