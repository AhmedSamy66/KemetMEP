using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Autodesk.Revit.UI;

namespace SprinklersCounter.UI
{
    /// <summary>
    /// Loads the ribbon icons, PNG files embedded in the DLL (Resources\*.png), like the icons of the MEP Panel host.
    /// A missing icon never breaks the ribbon: the button simply has no image.
    /// </summary>
    internal static class RibbonIcons
    {
        private const string ResourcePrefix = "SprinklersCounter.Resources.";
        private const string CountIcon = "count";
        private const int SmallSize = 16;
        private const int LargeSize = 32;

        public static void ApplyCount(PushButtonData button)
        {
            if (button == null) return;
            button.LargeImage = Load(CountIcon + LargeSize + ".png");
            button.Image = Load(CountIcon + SmallSize + ".png");
        }

        private static ImageSource Load(string fileName)
        {
            try
            {
                using (Stream stream = typeof(RibbonIcons).Assembly.GetManifestResourceStream(ResourcePrefix + fileName))
                {
                    if (stream == null)
                    {
                        Debug.WriteLine("[SprinklersCounter] Ribbon icon not found: " + fileName);
                        return null;
                    }

                    var image = new BitmapImage();
                    image.BeginInit();
                    image.CacheOption = BitmapCacheOption.OnLoad;   // read it all now, so the stream can be closed
                    image.StreamSource = stream;
                    image.EndInit();
                    image.Freeze();
                    return image;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[SprinklersCounter] Ribbon icon '" + fileName + "' could not be loaded: " + ex.Message);
                return null;
            }
        }
    }
}
