namespace Cantilever.Models
{
    /// <summary>
    /// The last values typed in the window, in %LOCALAPPDATA%\MEPPanel\Cantilever.settings (XML, KemetKit.UserSettingsFile).
    /// Public with read/write properties: XmlSerializer needs that.
    /// </summary>
    public sealed class CantileverUserSettings
    {
        public string Family { get; set; }
        public string DistanceFrom { get; set; }
        public string MaxSpacing { get; set; }
        public string MinLength { get; set; }
        public string MaxLength { get; set; }
        public string MaxArmLength { get; set; }
        // PickedWallAndElement of older files (the mode is gone) is ignored by XmlSerializer.
    }
}
