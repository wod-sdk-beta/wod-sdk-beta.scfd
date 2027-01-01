using System.Text.RegularExpressions;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

/// <summary>Takes contacts out of a text a model wrote: addresses, messenger links, usernames and phone numbers.</summary>
internal static partial class ContactScrub
{
    /// <summary>What stands where a contact was.</summary>
    internal const string Removed = "…";

    /// <summary>Removes every contact; a price, a date or a size stays.</summary>
    internal static string? Apply(string? value)
    {
        return string.IsNullOrEmpty(value) ? value : PhoneScrub.Apply(ApplyToNames(value));
    }

    /// <summary>Removes the contacts that are no phone number.</summary>
    internal static string ApplyToNames(string value)
    {
        return Handle().Replace(Messenger().Replace(Email().Replace(value, Removed), Removed), Removed);
    }

    [GeneratedRegex(@"[\w.+-]+@[\w-]+\.[\w.-]+", RegexOptions.CultureInvariant)]
    private static partial Regex Email();

    [GeneratedRegex(@"(?<![\w.])@[A-Za-z0-9_]{4,}", RegexOptions.CultureInvariant)]
    private static partial Regex Handle();

    [GeneratedRegex(@"\b(?:t\.me|wa\.me|telegram\.me)/\S*", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex Messenger();
}
