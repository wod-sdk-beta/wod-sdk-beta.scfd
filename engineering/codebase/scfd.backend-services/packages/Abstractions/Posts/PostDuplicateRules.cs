using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Extraction;

namespace WoD.Sdk.Beta.Be.Scfd.Posts;

/// <summary>Holds what makes two readings one post and what keeps them apart; pure.</summary>
internal static class PostDuplicateRules
{
    /// <summary>Holds the shortest projection or post text whose equality alone joins two links.</summary>
    internal const int MinJoinTextLength = 64;

    /// <summary>Returns the text a post is matched by: composed, lower case, one space between words.</summary>
    internal static string NormalizeText(PostEnvelope value)
    {
        return Regex.Replace(
            $"{value.Title}\n{value.Text}".Normalize(NormalizationForm.FormC).ToLowerInvariant(), @"\s+", " ").Trim();
    }

    /// <summary>Tells whether a link may share a post with a link of another page; a part or a reply may not.</summary>
    internal static bool CanJoin(LinkRoleType roleType)
    {
        return roleType is not (LinkRoleType.Part or LinkRoleType.Reply);
    }

    /// <summary>Tells whether two readings name the same contacts.</summary>
    internal static bool HasSameContacts(PostEnvelope first, PostEnvelope second)
    {
        return first.Contacts.SequenceEqual(second.Contacts);
    }

    /// <summary>Hashes an envelope's dates and prices for duplicate matching.</summary>
    /// <param name="value">The envelope.</param>
    /// <param name="wire">The options the envelope is stored with.</param>
    /// <remarks>The hashed key names never change, so every stored <c>num_sig</c> still matches.</remarks>
    internal static byte[] NumberSignature(PostEnvelope value, JsonSerializerOptions wire)
    {
        return MD5.HashData(Encoding.UTF8.GetBytes(
            JsonSerializer.Serialize(new { value.Dates, value.Prices }, wire)
                .Replace("\"roleType\":", "\"role\":", StringComparison.Ordinal)
                .Replace("\"precisionLevel\":", "\"precision\":", StringComparison.Ordinal)
                .Replace("\"certaintyType\":", "\"certainty\":", StringComparison.Ordinal)
                .Replace("\"isYearInferred\":", "\"yearInferred\":", StringComparison.Ordinal)
                .Replace("\"isNegotiable\":", "\"negotiable\":", StringComparison.Ordinal)));
    }
}
