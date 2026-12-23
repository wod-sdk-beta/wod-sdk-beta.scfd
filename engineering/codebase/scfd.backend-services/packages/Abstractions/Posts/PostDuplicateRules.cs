using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Extraction;

namespace WoD.Sdk.Beta.Be.Scfd.Posts;

/// <summary>Holds what keeps two readings of one text apart as two posts; pure.</summary>
internal static class PostDuplicateRules
{
    /// <summary>Tells whether a link may share a post with a link of another page; a part or a reply may not.</summary>
    internal static bool CanJoin(LinkRoleType roleType) => roleType is not (LinkRoleType.Part or LinkRoleType.Reply);

    /// <summary>Tells whether two readings name the same contacts.</summary>
    internal static bool HasSameContacts(PostEnvelope first, PostEnvelope second) => first.Contacts.SequenceEqual(second.Contacts);

    /// <summary>Hashes an envelope's dates and prices for duplicate matching.</summary>
    /// <param name="value">The envelope.</param>
    /// <param name="wire">The options the envelope is stored with.</param>
    /// <remarks>The hashed key names never change, so every stored <c>num_sig</c> still matches.</remarks>
    internal static byte[] NumberSignature(PostEnvelope value, JsonSerializerOptions wire) => MD5.HashData(Encoding.UTF8.GetBytes(
        JsonSerializer.Serialize(new { value.Dates, value.Prices }, wire)
            .Replace("\"roleType\":", "\"role\":", StringComparison.Ordinal)
            .Replace("\"precisionLevel\":", "\"precision\":", StringComparison.Ordinal)
            .Replace("\"certaintyType\":", "\"certainty\":", StringComparison.Ordinal)
            .Replace("\"isYearInferred\":", "\"yearInferred\":", StringComparison.Ordinal)
            .Replace("\"isNegotiable\":", "\"negotiable\":", StringComparison.Ordinal)));
}
