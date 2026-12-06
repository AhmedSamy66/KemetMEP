using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Autodesk.Revit.UI;

namespace KemetUI
{
    /// <summary>
    /// Entry point of the Kemet design system for a window. Every window of every add-in calls
    /// <see cref="Initialize"/> once in its constructor (after InitializeComponent) and nothing else about look and feel.
    /// It (1) makes the window owned by the Revit main window, (2) applies the light or dark palette,
    /// (3) darkens the Windows title bar when the dark palette is used.
    /// The chosen mode is stored in one small file shared by all add-ins, so the whole tab always looks the same:
    /// %LOCALAPPDATA%\MEPPanel\theme.txt (one word: Auto, Light or Dark; missing file = Auto).
    /// </summary>
    internal static class KemetTheme
    {
        private const string SettingsFolderName = "MEPPanel";
        private const string SettingsFileName = "theme.txt";
        private const string DarkPaletteResourcePath = "UI/Design/Palette.Dark.xaml";

        // Windows 10 1809+ / 11: value 20 (19 on early Windows 10 builds) turns the title bar dark.
        private const int DwmUseImmersiveDarkMode = 20;
        private const int DwmUseImmersiveDarkModeBefore20H1 = 19;

        /// <summary>Call from the window constructor, after InitializeComponent().</summary>
        public static void Initialize(Window window, IntPtr revitMainWindowHandle)
        {
            if (window == null) throw new ArgumentNullException("window");

            if (revitMainWindowHandle != IntPtr.Zero)
            {
                // Owned by Revit: stays above Revit only, minimizes with it, centred on it.
                new WindowInteropHelper(window) { Owner = revitMainWindowHandle };
                window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            else
            {
                window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }

            bool dark = ResolveIsDark(LoadMode());
            ApplyPalette(window, dark);
            window.SourceInitialized += (sender, args) => SetDarkTitleBar(window, dark);
        }

        public static ThemeMode LoadMode()
        {
            try
            {
                string path = GetSettingsFilePath();
                if (!File.Exists(path)) return ThemeMode.Auto;

                ThemeMode mode;
                return Enum.TryParse(File.ReadAllText(path).Trim(), true, out mode) ? mode : ThemeMode.Auto;
            }
            catch (Exception)
            {
                return ThemeMode.Auto;
            }
        }

        public static void SaveMode(ThemeMode mode)
        {
            try
            {
                string path = GetSettingsFilePath();
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, mode.ToString());
            }
            catch (Exception ex)
            {
                Debug.WriteLine("KemetTheme: theme could not be saved: " + ex.Message);
            }
        }

        public static bool ResolveIsDark(ThemeMode mode)
        {
            switch (mode)
            {
                case ThemeMode.Dark: return true;
                case ThemeMode.Light: return false;
                default: return IsRevitThemeDark();
            }
        }

        /// <summary>Revit 2024+ exposes UIThemeManager.CurrentTheme. Read through reflection so one source builds for every version.</summary>
        private static bool IsRevitThemeDark()
        {
            try
            {
                Type themeManager = typeof(UIApplication).Assembly.GetType("Autodesk.Revit.UI.UIThemeManager");
                PropertyInfo currentTheme = themeManager == null
                    ? null
                    : themeManager.GetProperty("CurrentTheme", BindingFlags.Public | BindingFlags.Static);
                object value = currentTheme == null ? null : currentTheme.GetValue(null, null);
                return value != null && value.ToString().IndexOf("Dark", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// The light palette is merged in XAML. For dark, every brush of Palette.Dark.xaml is put straight into the window's
        /// own resources, where it wins over the merged light one; controls use DynamicResource, so they follow.
        /// </summary>
        private static void ApplyPalette(Window window, bool dark)
        {
            if (!dark) return;

            try
            {
                string assemblyName = typeof(KemetTheme).Assembly.GetName().Name;
                var uri = new Uri("pack://application:,,,/" + assemblyName + ";component/" + DarkPaletteResourcePath, UriKind.Absolute);
                var darkPalette = new ResourceDictionary { Source = uri };

                foreach (DictionaryEntry entry in darkPalette)
                {
                    window.Resources[entry.Key] = entry.Value;
                }
            }
            catch (Exception ex)
            {
                // A missing palette must never stop a tool from opening: it simply stays light.
                Debug.WriteLine("KemetTheme: dark palette not applied: " + ex.Message);
            }
        }

        private static void SetDarkTitleBar(Window window, bool dark)
        {
            if (!dark) return;

            try
            {
                IntPtr handle = new WindowInteropHelper(window).Handle;
                int enabled = 1;
                if (DwmSetWindowAttribute(handle, DwmUseImmersiveDarkMode, ref enabled, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(handle, DwmUseImmersiveDarkModeBefore20H1, ref enabled, sizeof(int));
                }
            }
            catch (Exception)
            {
                // Cosmetic only (old Windows without dwmapi support).
            }
        }

        private static string GetSettingsFilePath()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                SettingsFolderName,
                SettingsFileName);
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int valueSize);
    }
}
