using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MEPPanel.Services
{
    /// <summary>
    /// Finds the stand-alone add-in DLLs that the ribbon buttons point to.
    /// Layout: MEPPanel.addin in %APPDATA%\Autodesk\Revit\Addins\&lt;version&gt;, and next to it the folder MEPPanel
    /// that holds every DLL (the host and all stand-alone add-ins). Search order:
    ///   1. the folder of MEPPanel.dll itself
    ///   2. %APPDATA%\Autodesk\Revit\Addins\&lt;version&gt;\MEPPanel (the same folder; only differs when MEPPanel runs from somewhere else)
    /// </summary>
    internal static class AddinLocator
    {
        /// <summary>Folder next to MEPPanel.addin that holds all DLLs (same name as the manifest).</summary>
        private const string DllFolderName = "MEPPanel";

        public static IReadOnlyList<string> GetSearchDirectories(string revitVersion)
        {
            var dirs = new List<string>();

            Add(dirs, Path.GetDirectoryName(typeof(AddinLocator).Assembly.Location));

            Add(dirs, Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Autodesk", "Revit", "Addins", revitVersion, DllFolderName));

            return dirs;
        }

        /// <summary>Returns the full path of the first match, or null when the DLL is not installed.</summary>
        public static string Find(string dllFileName, IReadOnlyList<string> directories)
        {
            foreach (string dir in directories)
            {
                string path = Path.Combine(dir, dllFileName);
                if (File.Exists(path))
                    return path;
            }
            return null;
        }

        private static void Add(List<string> dirs, string dir)
        {
            if (string.IsNullOrWhiteSpace(dir))
                return;

            if (!dirs.Contains(dir, StringComparer.OrdinalIgnoreCase))
                dirs.Add(dir);
        }
    }
}
