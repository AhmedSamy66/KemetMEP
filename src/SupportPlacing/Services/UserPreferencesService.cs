using System;
using System.IO;
using System.Xml.Serialization;
using SupportPlacing.Helpers;
using SupportPlacing.Models;

namespace SupportPlacing.Services
{
    /// <summary>Remembers the last dialog values in %LOCALAPPDATA%\MEPPanel\SupportPlacing.settings (XML, per Windows user).</summary>
    internal sealed class UserPreferencesService
    {
        private static string FilePath
        {
            get
            {
                string folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    SupportConstants.PreferencesFolderName);
                return Path.Combine(folder, SupportConstants.PreferencesFileName);
            }
        }

        /// <summary>Returns null when nothing is saved yet or the file is unreadable (a broken file must never stop the add-in).</summary>
        public UserPreferences Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return null;
                XmlSerializer serializer = new XmlSerializer(typeof(UserPreferences));
                using (FileStream stream = File.OpenRead(FilePath))
                    return (UserPreferences)serializer.Deserialize(stream);
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (InvalidOperationException) { return null; }   // thrown by XmlSerializer for a corrupt file
        }

        public void Save(UserPreferences preferences)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                XmlSerializer serializer = new XmlSerializer(typeof(UserPreferences));
                using (FileStream stream = File.Create(FilePath))
                    serializer.Serialize(stream, preferences);
            }
            catch (IOException) { }                      // preferences are a convenience: failing to save is not an error
            catch (UnauthorizedAccessException) { }
        }
    }
}
