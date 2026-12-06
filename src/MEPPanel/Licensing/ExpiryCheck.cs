using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;

namespace MEPPanel.Licensing
{
    internal enum ExpiryStatus { Valid, Expired, Unverified }

    /// <summary>
    /// General soft-expiry check. The current date comes from the internet (the "Date" header of well-known sites),
    /// never from the PC clock. The sources are asked at the same time, so the check takes at most one timeout.
    /// Nothing product-specific lives here: the date and the sources are passed in (see <see cref="LicensePolicy"/>).
    /// </summary>
    internal static class ExpiryCheck
    {
        /// <returns>Unverified when no source answered (no internet), otherwise Valid / Expired.</returns>
        public static ExpiryStatus Check(DateTimeOffset expiresOn, IReadOnlyList<string> timeSources, TimeSpan timeout)
        {
            DateTimeOffset? now = GetInternetTime(timeSources, timeout);
            if (now == null)
                return ExpiryStatus.Unverified;

            return now.Value > expiresOn ? ExpiryStatus.Expired : ExpiryStatus.Valid;
        }

        private static DateTimeOffset? GetInternetTime(IReadOnlyList<string> timeSources, TimeSpan timeout)
        {
            try
            {
                // Task.Run keeps the requests off Revit's UI context, so blocking on the result cannot deadlock
                return Task.Run(() => GetInternetTimeAsync(timeSources, timeout)).GetAwaiter().GetResult();
            }
            catch
            {
                return null;
            }
        }

        private static async Task<DateTimeOffset?> GetInternetTimeAsync(IReadOnlyList<string> timeSources, TimeSpan timeout)
        {
            using (var http = new HttpClient { Timeout = timeout })
            {
                List<Task<DateTimeOffset?>> pending = timeSources.Select(url => GetServerDateAsync(http, url)).ToList();

                // several sources, so one blocked site does not lock everybody out: the first valid answer wins
                while (pending.Count > 0)
                {
                    Task<DateTimeOffset?> finished = await Task.WhenAny(pending).ConfigureAwait(false);
                    pending.Remove(finished);

                    DateTimeOffset? date = await finished.ConfigureAwait(false);
                    if (date != null)
                        return date;
                }
                return null;
            }
        }

        /// <summary>Never throws: a failing source simply returns null.</summary>
        private static async Task<DateTimeOffset?> GetServerDateAsync(HttpClient http, string url)
        {
            try
            {
                using (var request = new HttpRequestMessage(HttpMethod.Head, url))
                using (HttpResponseMessage response = await http.SendAsync(request).ConfigureAwait(false))
                {
                    return response.Headers.Date; // server time, already parsed
                }
            }
            catch
            {
                return null;
            }
        }
    }
}
