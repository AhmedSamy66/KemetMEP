using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Autodesk.Revit.UI;

namespace MepWizard.UI
{
    /// <summary>
    /// Sets icon / text / tooltip of the MEP Wizard ribbon buttons and updates the Gizmo button when its state changes.
    /// The icons are PNG files embedded in the DLL (Resources\*.png), like the icons of the MEP Panel host.
    /// A missing icon never breaks the ribbon: the button simply has no image.
    /// </summary>
    internal static class RibbonIcons
    {
        private const string ResourcePrefix = "MepWizard.Resources.";
        private const int SmallSize = 16;
        private const int LargeSize = 32;

        private const string BranchIcon = "branch";
        private const string GizmoOnIcon = "gizmoOn";
        private const string GizmoOffIcon = "gizmoOff";
        private const string SettingsIcon = "settings";

        private static readonly Assembly Asm = typeof(RibbonIcons).Assembly;
        private static readonly Dictionary<string, ImageSource> Cache =
            new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);

        // ------------------------------------------------------------ Branch (static)
        public static void ApplyBranch(PushButton button)
        {
            if (button == null) return;
            SetImages(button, BranchIcon);
            button.ItemText = "Branch";
            button.ToolTip = "Pick a point on a pipe, duct or cable tray and choose the direction and length of a branch.";
        }

        // ------------------------------------------------------------ Gizmo ON / OFF
        public static void ApplyGizmo(PushButton button, bool on)
        {
            if (button == null) return;
            SetImages(button, on ? GizmoOnIcon : GizmoOffIcon);
            button.ItemText = on ? "Gizmo\nON" : "Gizmo\nOFF";
            button.ToolTip = on ? "Connector Gizmo is ON - click to turn it off"
                                : "Connector Gizmo is OFF - click to turn it on";
        }

        // ------------------------------------------------------------ Settings (static)
        public static void ApplySettings(PushButton button)
        {
            if (button == null) return;
            SetImages(button, SettingsIcon);
            button.ItemText = "Settings";
            button.ToolTip = "MEP Wizard settings (Gizmo, Branch, snapping, appearance).";
        }

        // ================================================================ loading
        private static void SetImages(PushButton button, string iconName)
        {
            button.LargeImage = Load(iconName + LargeSize + ".png");
            button.Image = Load(iconName + SmallSize + ".png");
        }

        private static ImageSource Load(string fileName)
        {
            ImageSource cached;
            if (Cache.TryGetValue(fileName, out cached)) return cached;

            ImageSource icon = null;
            try
            {
                using (Stream stream = Asm.GetManifestResourceStream(ResourcePrefix + fileName))
                {
                    if (stream != null)
                    {
                        var image = new BitmapImage();
                        image.BeginInit();
                        image.CacheOption = BitmapCacheOption.OnLoad;   // read it all now, so the stream can be closed
                        image.StreamSource = stream;
                        image.EndInit();
                        image.Freeze();
                        icon = image;
                    }
                    else
                    {
                        Debug.WriteLine("[MepWizard] Ribbon icon not found: " + fileName);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[MepWizard] Ribbon icon '" + fileName + "' could not be loaded: " + ex.Message);
            }

            Cache[fileName] = icon;
            return icon;
        }
    }
}
