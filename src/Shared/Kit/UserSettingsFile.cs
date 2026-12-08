using System;
using System.IO;
using System.Xml.Serialization;

namespace KemetKit
{
    /// <summary>
    /// The values an add-in remembers between sessions (last dialog values), as XML in %LOCALAPPDATA%\MEPPanel\&lt;name&gt;.settings,
    /// per Windows user. <typeparamref name="T"/> is a public class with public read/write properties and their defaults.
    /// Reading or writing it never fails the add-in: the settings are a convenience.
    /// </summary>
    internal sealed class UserSettingsFile<T> where T : class, new()
    {
        private const string FolderName = "MEPPanel";
        private const string Extension = ".settings";

        private readonly string _filePath;

        /// <param name="name">File name without extension: the add-in's name, e.g. "FillParameters".</param>
        public UserSettingsFile(string name)
        {
            _filePath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), FolderName, name + Extension);
        }

        public string FilePath { get { return _filePath; } }

        /// <summary>The saved values, or null when nothing is saved yet or the file can not be read (then the caller keeps its defaults).</summary>
        public T Load()
        {
            try
            {
                if (!File.Exists(_filePath)) return null;
                XmlSerializer serializer = new XmlSerializer(typeof(T));
                using (FileStream stream = File.OpenRead(_filePath))
                {
                    return serializer.Deserialize(stream) as T;
                }
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (InvalidOperationException) { return null; }   // XmlSerializer: corrupt file, or a file in an older format
        }

        public void Save(T settings)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_filePath));
                XmlSerializer serializer = new XmlSerializer(typeof(T));
                using (FileStream stream = File.Create(_filePath))
                {
                    serializer.Serialize(stream, settings);
                }
            }
            catch (IOException) { }                     // not being able to remember the values must never disturb the work
            catch (UnauthorizedAccessException) { }
            catch (InvalidOperationException) { }
        }
    }
}
