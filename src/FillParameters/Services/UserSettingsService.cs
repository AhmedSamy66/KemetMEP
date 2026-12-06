using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using FillParameters.Models;

namespace FillParameters.Services
{
    /// <summary>
    /// Remembers the last values typed in the window (parameter names, CSV file, ...) in a small text file
    /// next to the host add-in's log: %LOCALAPPDATA%\MEPPanel\FillParameters.settings. Failing to read or write it is harmless.
    /// </summary>
    internal sealed class UserSettingsService
    {
        private const string KeyLinkName = "LinkName";
        private const string KeyRoomNameParameter = "RoomNameParameter";
        private const string KeyRoomNumberParameter = "RoomNumberParameter";
        private const string KeyGuidParameter = "GuidParameter";
        private const string KeyCsvFilePath = "CsvFilePath";
        private const string KeyCsvIdColumn = "CsvIdColumn";
        private const string KeySkipEmptyValues = "SkipEmptyValues";
        private const string KeySelectedTabIndex = "SelectedTabIndex";

        private readonly string _filePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MEPPanel", "FillParameters.settings");

        public FillParametersSettings Load()
        {
            var settings = new FillParametersSettings();

            try
            {
                if (!File.Exists(_filePath))
                {
                    return settings;
                }

                foreach (string line in File.ReadAllLines(_filePath, Encoding.UTF8))
                {
                    int separator = line.IndexOf('=');
                    if (separator <= 0)
                    {
                        continue;
                    }

                    string key = line.Substring(0, separator).Trim();
                    string value = line.Substring(separator + 1);
                    Apply(settings, key, value);
                }
            }
            catch (IOException)
            {
                // Settings are a convenience: start with the defaults.
            }
            catch (UnauthorizedAccessException)
            {
            }

            return settings;
        }

        public void Save(FillParametersSettings settings)
        {
            var lines = new List<string>
            {
                KeyLinkName + "=" + OneLine(settings.LinkName),
                KeyRoomNameParameter + "=" + OneLine(settings.RoomNameParameter),
                KeyRoomNumberParameter + "=" + OneLine(settings.RoomNumberParameter),
                KeyGuidParameter + "=" + OneLine(settings.GuidParameter),
                KeyCsvFilePath + "=" + OneLine(settings.CsvFilePath),
                KeyCsvIdColumn + "=" + OneLine(settings.CsvIdColumn),
                KeySkipEmptyValues + "=" + settings.SkipEmptyValues.ToString(CultureInfo.InvariantCulture),
                KeySelectedTabIndex + "=" + settings.SelectedTabIndex.ToString(CultureInfo.InvariantCulture)
            };

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_filePath));
                File.WriteAllLines(_filePath, lines, Encoding.UTF8);
            }
            catch (IOException)
            {
                // Not being able to remember the values must never disturb the work.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        private static void Apply(FillParametersSettings settings, string key, string value)
        {
            switch (key)
            {
                case KeyLinkName:
                    settings.LinkName = value;
                    break;
                case KeyRoomNameParameter:
                    settings.RoomNameParameter = value;
                    break;
                case KeyRoomNumberParameter:
                    settings.RoomNumberParameter = value;
                    break;
                case KeyGuidParameter:
                    settings.GuidParameter = value;
                    break;
                case KeyCsvFilePath:
                    settings.CsvFilePath = value;
                    break;
                case KeyCsvIdColumn:
                    settings.CsvIdColumn = value;
                    break;
                case KeySkipEmptyValues:
                    bool skipEmpty;
                    if (bool.TryParse(value, out skipEmpty))
                    {
                        settings.SkipEmptyValues = skipEmpty;
                    }

                    break;
                case KeySelectedTabIndex:
                    int tabIndex;
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out tabIndex) && tabIndex >= 0 && tabIndex <= 2)
                    {
                        settings.SelectedTabIndex = tabIndex;
                    }

                    break;
            }
        }

        private static string OneLine(string value)
        {
            return (value ?? string.Empty).Replace("\r", " ").Replace("\n", " ");
        }
    }
}
