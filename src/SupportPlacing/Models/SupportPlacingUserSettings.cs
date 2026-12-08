namespace SupportPlacing.Models
{
    /// <summary>
    /// The last values typed in the window, in %LOCALAPPDATA%\MEPPanel\SupportPlacing.settings (XML, KemetKit.UserSettingsFile).
    /// Public with read/write properties: XmlSerializer needs that.
    /// </summary>
    public sealed class SupportPlacingUserSettings
    {
        public string Family { get; set; }
        public int CategoryIndex { get; set; }
        public string DistanceFrom { get; set; }
        public string DistanceBetween { get; set; }
        public string SisterDistance { get; set; }
        public string MinLength { get; set; }
        public string MaxLength { get; set; }
        public bool UseMinDimension { get; set; }
        public bool UseMaxDimension { get; set; }
        public string MinDimension { get; set; }
        public string MaxDimension { get; set; }
        public bool UseMinSlope { get; set; }
        public bool UseMaxSlope { get; set; }
        public string MinSlope { get; set; }
        public string MaxSlope { get; set; }
        public bool UseMinDegree { get; set; }
        public bool UseMaxDegree { get; set; }
        public string MinDegree { get; set; }
        public string MaxDegree { get; set; }
        public bool AllElements { get; set; }
    }
}
