namespace FillParameters.Models
{
    /// <summary>
    /// What the window remembers between sessions, in %LOCALAPPDATA%\MEPPanel\FillParameters.settings (XML, KemetKit.UserSettingsFile).
    /// Public with read/write properties: XmlSerializer needs that.
    /// </summary>
    public sealed class FillParametersUserSettings
    {
        public string LinkName { get; set; } = string.Empty;

        public string RoomNameParameter { get; set; } = string.Empty;

        public string RoomNumberParameter { get; set; } = string.Empty;

        public string GuidParameter { get; set; } = string.Empty;

        public string CsvFilePath { get; set; } = string.Empty;

        public string CsvIdColumn { get; set; } = string.Empty;

        public bool SkipEmptyValues { get; set; } = true;

        public int SelectedTabIndex { get; set; }
    }
}
