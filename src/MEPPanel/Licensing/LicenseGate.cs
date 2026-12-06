using System;
using System.Threading.Tasks;

namespace MEPPanel.Licensing
{
    internal sealed class LicenseResult
    {
        private LicenseResult(bool isAllowed, string reason, string message)
        {
            IsAllowed = isAllowed;
            Reason = reason;
            Message = message;
        }

        public bool IsAllowed { get; }

        /// <summary>Short text for the log.</summary>
        public string Reason { get; }

        /// <summary>Text for the user (TaskDialog).</summary>
        public string Message { get; }

        public static LicenseResult Allowed()
        {
            return new LicenseResult(true, "ok", null);
        }

        public static LicenseResult Blocked(string reason, string message)
        {
            return new LicenseResult(false, reason, message);
        }
    }

    /// <summary>
    /// The startup checks of the whole tab, one method per check. Each Check...() starts its work immediately and returns a task,
    /// so the checks the caller lists run at the same time; <see cref="Run"/> then reads the results in the listed order.
    /// Stand-alone add-ins contain no checks of their own - if the gate says no, the host builds no ribbon and starts nothing.
    /// </summary>
    internal static class LicenseGate
    {
        /// <summary>Soft expiry date from the internet. Passes without internet when <c>LicensePolicy.ExpiresOn</c> is null.</summary>
        public static Task<LicenseResult> CheckExpiry()
        {
            if (!LicensePolicy.ExpiresOn.HasValue)
                return Task.FromResult(LicenseResult.Allowed());

            return Task.Run(() => EvaluateExpiry());
        }

        /// <summary>License file on the network share.</summary>
        public static Task<LicenseResult> CheckLicenseFile()
        {
            return Task.Run(() => EvaluateLicenseFile());
        }

        /// <summary>Windows domain of the current user.</summary>
        public static Task<LicenseResult> CheckDomain()
        {
            return Task.FromResult(EvaluateDomain());
        }

        /// <summary>Returns the first check (in the given order) that says no, or Allowed when all pass or none is listed.</summary>
        public static LicenseResult Run(Task<LicenseResult>[] checks)
        {
            foreach (Task<LicenseResult> check in checks)
            {
                LicenseResult result;
                try
                {
                    result = check.Result;
                }
                catch (Exception ex)
                {
                    return LicenseResult.Blocked("a check failed unexpectedly: " + ex.Message,
                        "The " + LicensePolicy.ProductName + " license check failed unexpectedly.\n" +
                        "Please contact your BIM administrator.");
                }

                if (!result.IsAllowed)
                    return result;
            }
            return LicenseResult.Allowed();
        }

        private static LicenseResult EvaluateExpiry()
        {
            switch (ExpiryCheck.Check(LicensePolicy.ExpiresOn.Value, LicensePolicy.TimeSources, LicensePolicy.InternetTimeout))
            {
                case ExpiryStatus.Expired:
                    return LicenseResult.Blocked("expired",
                        "This version of " + LicensePolicy.ProductName + " has expired. Please get an updated version.");

                case ExpiryStatus.Unverified:
                    return LicenseResult.Blocked("date could not be verified (no internet)",
                        LicensePolicy.ProductName + " needs an internet connection to start. Connect and restart Revit.");

                default:
                    return LicenseResult.Allowed();
            }
        }

        private static LicenseResult EvaluateLicenseFile()
        {
            switch (InternalCheck.CheckLicenseFile(LicensePolicy.LicenseFilePath, LicensePolicy.LicenseFileSha256, LicensePolicy.LicenseFileTimeout))
            {
                case LicenseFileStatus.NotFound:
                    return LicenseResult.Blocked("license file not reachable",
                        "Can't reach the license server.\n" +
                        "Please check that the network drive (Data Exchange) is connected and try again.");

                case LicenseFileStatus.ReadError:
                    return LicenseResult.Blocked("license file could not be read",
                        "There is a problem with the license server.\n" +
                        "Please check your network connection and contact your BIM administrator.");

                case LicenseFileStatus.Invalid:
                    return LicenseResult.Blocked("license file content does not match",
                        "License verification failed.\n" +
                        "The license data on the server is invalid or has been changed.\n" +
                        "Please contact your BIM administrator.");

                default:
                    return LicenseResult.Allowed();
            }
        }

        private static LicenseResult EvaluateDomain()
        {
            if (InternalCheck.IsInDomain(LicensePolicy.AllowedDomain))
                return LicenseResult.Allowed();

            string current = InternalCheck.GetCurrentDomain();
            return LicenseResult.Blocked("domain '" + current + "' is not allowed",
                LicensePolicy.ProductName + " can only run on the " + LicensePolicy.AllowedDomain + " network.\n" +
                "Current domain: " + current);
        }
    }
}
