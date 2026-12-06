using System;

namespace MEPPanel.Licensing
{
    /// <summary>
    /// The ONE place with the licensing values of the Kemet MEP tab. Everything else in the Licensing folder is generic.
    /// </summary>
    internal static class LicensePolicy
    {
        public const string ProductName = "Kemet MEP";

        // ---- soft expiry (null = never expires; then no internet is needed)
        public static readonly DateTimeOffset? ExpiresOn = new DateTimeOffset(2026, 12, 30, 0, 0, 0, TimeSpan.Zero);

        public static readonly string[] TimeSources =
        {
            "https://www.google.com/",
            "https://www.microsoft.com/",
            "https://www.cloudflare.com/"
        };

        public static readonly TimeSpan InternetTimeout = TimeSpan.FromSeconds(4);

        // ---- license file on the network share
        public const string LicenseFilePath = @"\\192.168.30.18\Data Exchange\A.Samy\data.txt";

        /// <summary>SHA-256 (hex) of the text that must be inside the license file.</summary>
        public const string LicenseFileSha256 = "91f128e69957da9199641b0d4dc2baaf62a0410ad9d837c3f3d78b4aa64ae8be";

        public static readonly TimeSpan LicenseFileTimeout = TimeSpan.FromSeconds(5);

        // ---- the Windows domain this product may run on
        public const string AllowedDomain = "KEMET";
    }
}
