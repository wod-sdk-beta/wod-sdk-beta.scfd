using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using WoD.Sdk.Beta.Be.Foundation.Text;
using WoD.Sdk.Beta.Be.Scfd.Extraction;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

/// <summary>Turns a post into what the pass hashes and what its prompt receives.</summary>
internal static class PostTagsContent
{
    private const char Separator = '\u001f';
    private const int MaxDates = 10;
    private const int MaxPlaces = 5;

    /// <summary>Gets the SQL twin of <see cref="Hash(string?, string?)"/> over <c>scfd.posts.base</c>.</summary>
    internal static string SqlHash(string baseColumn)
    {
        return $"sha256(convert_to(COALESCE({baseColumn}->>'title','') || chr(31) || COALESCE({baseColumn}->>'text',''),'UTF8'))";
    }

    /// <summary>Hashes the title and text only, so a revision that only writes tags back keeps the hash.</summary>
    internal static byte[] Hash(string? title, string? text)
    {
        return SHA256.HashData(Encoding.UTF8.GetBytes($"{title}{Separator}{text}"));
    }

    /// <summary>Hashes an envelope's title and text.</summary>
    internal static byte[] Hash(PostEnvelope envelope)
    {
        return Hash(envelope.Title, envelope.Text);
    }

    /// <summary>Whether the post has anything to tag.</summary>
    internal static bool HasContent(PostEnvelope envelope)
    {
        return !string.IsNullOrWhiteSpace(envelope.Title) || !string.IsNullOrWhiteSpace(envelope.Text);
    }

    /// <summary>Cuts <paramref name="text"/> to <paramref name="max"/> characters, never mid-surrogate-pair.</summary>
    internal static string Cut(string? text, int max)
    {
        return TextExtensions.Cut(text ?? "", max);
    }

    /// <summary>Builds the prompt variables; an absent one reads <c>unknown</c> or <c>none</c>, never empty.</summary>
    internal static Dictionary<string, string?> Variables(
        PostEnvelope envelope,
        string? sourceCategory,
        string taxonomy,
        int maxTextChars,
        DateTimeOffset? firstSeen = null)
    {
        return new()
        {
            ["title"] = Title(envelope),
            ["text"] = Text(envelope, maxTextChars),
            ["sourceCategory"] = string.IsNullOrWhiteSpace(sourceCategory) ? "unknown" : sourceCategory.Trim(),
            ["language"] = envelope.Language?.Code ?? "und",
            ["dates"] = Dates(envelope.Dates),
            ["place"] = Place(envelope.Location),
            ["postedAt"] = PostedAt(envelope.PostedAt, firstSeen),
            ["taxonomy"] = taxonomy,
        };
    }

    /// <summary>Gets the title a prompt receives: trimmed and phone-scrubbed, never null.</summary>
    internal static string Title(PostEnvelope envelope)
    {
        return PhoneScrub.Apply(envelope.Title?.Trim()) ?? "";
    }

    /// <summary>Gets the text a prompt receives: phone-scrubbed, then cut to <paramref name="maxTextChars"/>.</summary>
    internal static string Text(PostEnvelope envelope, int maxTextChars)
    {
        return Cut(PhoneScrub.Apply(envelope.Text), maxTextChars);
    }

    /// <summary>Renders the post's stated dates as <c>role: value[ – end]</c>; estimated dates stay out.</summary>
    internal static string Dates(IReadOnlyList<PostDate> dates)
    {
        var stated = dates.Where(date => date.CertaintyType != DateCertaintyType.Estimated).Take(MaxDates).ToArray();
        return stated.Length == 0 ? "none"
            : string.Join("; ", stated.Select(date =>
                $"{date.RoleType.ToString().ToLowerInvariant()}: {date.Value}{(date.End is { Length: > 0 } end ? " – " + end : "")}"));
    }

    /// <summary>Renders where the post is about from its location mentions.</summary>
    internal static string Place(PostLocation? location)
    {
        var mentions = location?.Mentions.Select(mention => mention.Text.Trim()).Where(text => text.Length > 0)
            .Distinct(StringComparer.Ordinal).Take(MaxPlaces).ToArray() ?? [];
        return mentions.Length == 0 ? "unknown" : string.Join(", ", mentions);
    }

    /// <summary>Renders the publication date as <c>yyyy-MM-dd</c>, or <c>unknown</c> with first seen.</summary>
    internal static string PostedAt(PostTimestamp? postedAt, DateTimeOffset? firstSeen = null)
    {
        if (Published(postedAt) is { } published)
            return published;

        return firstSeen is { } seen
            ? "unknown; first seen " + seen.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "unknown";
    }

    private static string? Published(PostTimestamp? postedAt)
    {
        if (postedAt?.Value is not { Length: >= 10 } value)
            return null;
        if (DateOnly.TryParseExact(value[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        return DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed)
            ? parsed.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null;
    }
}
