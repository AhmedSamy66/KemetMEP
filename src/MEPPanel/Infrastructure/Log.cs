using System;
using System.IO;

namespace MEPPanel.Infrastructure
{
    /// <summary>
    /// Tiny file logger (%LOCALAPPDATA%\MEPPanel\MEPPanel.log). Logging must never break Revit,
    /// so every failure inside it is swallowed.
    /// </summary>
    internal static class Log
    {
        private const long MaxBytes = 512 * 1024;

        private static readonly string FilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MEPPanel", "MEPPanel.log");

        public static void Info(string message)
        {
            Write("INFO", message);
        }

        public static void Error(string message, Exception ex = null)
        {
            Write("ERROR", ex == null ? message : message + " | " + ex);
        }

        private static void Write(string level, string message)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));

                var info = new FileInfo(FilePath);
                if (info.Exists && info.Length > MaxBytes)
                    info.Delete();

                File.AppendAllText(FilePath,
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " [" + level + "] " + message + Environment.NewLine);
            }
            catch
            {
                // intentionally ignored
            }
        }
    }
}
