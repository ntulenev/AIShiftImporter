using System.Net;

namespace AIShiftImporter.OpenAI;

/// <summary>Permits one short wait only after an explicit rate-limit refusal.</summary>
internal static class RateLimitPolicy
{
    internal static TimeSpan? RetryAfter(HttpResponseMessage response)
    {
        if (response.StatusCode != HttpStatusCode.TooManyRequests)
        {
            return null;
        }

        var header = response.Headers.RetryAfter;
        var delay = header?.Delta ?? (header?.Date - DateTimeOffset.UtcNow) ?? _fallback;
        return delay > _maximum ? null : delay < TimeSpan.Zero ? TimeSpan.Zero : delay;
    }

    private static readonly TimeSpan _maximum = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan _fallback = TimeSpan.FromSeconds(1);
}
