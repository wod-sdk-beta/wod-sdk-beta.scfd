using System.Text;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Extends a reply with what it says about itself: its wait, its text and the check it stands for.</summary>
internal static class SourceResponseExtensions
{
    /// <summary>Holds how much of a body the detectors read.</summary>
    internal const int ChallengeBodyBytes = 65536;

    /// <summary>Asks the detectors whether a reply refuses the page.</summary>
    /// <param name="response">The reply, whose headers and status are read.</param>
    /// <param name="challenges">The detectors.</param>
    /// <param name="asked">The URL the fetch was asked for.</param>
    /// <param name="landed">The URL the reply is for.</param>
    /// <param name="body">The decoded body, or none when it is not judged.</param>
    internal static ChallengeVerdict? FindChallenge(
        this HttpResponseMessage response,
        IChallengeDetector challenges,
        Uri asked,
        Uri landed,
        byte[] body)
    {
        return challenges.Detect(new ChallengeProbe
        {
            RequestUri = asked,
            FinalUri = landed,
            StatusCode = (int)response.StatusCode,
            ContentType = response.Content.Headers.ContentType?.MediaType,
            Headers = response.AllHeaders(),
            Body = response.DecodeText(body.AsSpan(0, Math.Min(body.Length, ChallengeBodyBytes)).ToArray())
        });
    }

    /// <summary>Gets the wait the reply asks for; null when it names none that can be read.</summary>
    internal static TimeSpan? RetryAfter(this HttpResponseMessage response, DateTimeOffset now)
    {
        return GenericChallengeDetector.ParseRetryAfter(response.AllHeaders(), now);
    }

    internal static IReadOnlyList<KeyValuePair<string, string>> AllHeaders(this HttpResponseMessage response)
    {
        return response.Headers.Concat(response.Content.Headers)
            .SelectMany(header => header.Value.Select(value => new KeyValuePair<string, string>(header.Key, value))).ToArray();
    }

    /// <summary>Reads a body as text in the charset the reply names, UTF-8 when it names none that is known.</summary>
    internal static string DecodeText(this HttpResponseMessage response, byte[] body)
    {
        string? charset = response.Content.Headers.ContentType?.CharSet;

        if (!string.IsNullOrWhiteSpace(charset))
        {
            try { return Encoding.GetEncoding(charset.Trim('"')).GetString(body); }
            catch (ArgumentException) { /* Unknown charset: use the web's UTF-8 default. */ }
        }

        return Encoding.UTF8.GetString(body);
    }
}
