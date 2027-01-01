using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Errors;

/// <summary>Creates the errors of the content source sync and its range writes.</summary>
internal static class ContentSourceSyncErrors
{
    /// <summary>Creates the error for a source whose publisher, platform or address differs from its row.</summary>
    /// <param name="key">The source's key.</param>
    /// <param name="fields">The names of the fields that differ.</param>
    /// <returns>The error.</returns>
    public static AppError ImmutableFieldsChanged(string key, IEnumerable<string> fields)
    {
        return AppErrorFactory.Conflict($"Content source {key} declares a new {string.Join(", ", fields)}; the stored row keeps its own.");
    }

    /// <summary>Creates the error for a declared source whose publisher the store does not hold.</summary>
    /// <param name="key">The source's key.</param>
    /// <param name="publisherKey">The publisher's key.</param>
    /// <returns>The error.</returns>
    public static AppError PublisherNotStored(string key, string publisherKey)
    {
        return AppErrorFactory.Conflict($"Content source {key} names publisher {publisherKey}, which the store does not hold.");
    }

    /// <summary>Creates the error for accepted sources that hold no settings row.</summary>
    /// <param name="count">The number of accepted sources without settings.</param>
    /// <returns>The error.</returns>
    public static AppError SettingsMissing(int count)
    {
        return AppErrorFactory.DataIntegrity($"{count} accepted content sources hold no settings row.");
    }

    /// <summary>Creates the error for an address two sources of one range propose.</summary>
    /// <param name="key">The source's key.</param>
    /// <param name="platformInstanceType">The platform the source publishes on.</param>
    /// <param name="url">The proposed address, as stored.</param>
    /// <returns>The error.</returns>
    public static AppError AddressRepeated(
        string key,
        PlatformInstanceType platformInstanceType,
        string url)
    {
        return AppErrorFactory.Conflict(
            $"Content source {key} and another one of the range both propose the {platformInstanceType} address '{url}'.");
    }

    /// <summary>Creates the error for a range with an address another writer took during the write.</summary>
    /// <returns>The error.</returns>
    public static AppError RangeAddressTaken()
    {
        return AppErrorFactory.Conflict("A source address of the range belongs to another content source.");
    }

    /// <summary>Creates the error for a range whose publisher changed during the write.</summary>
    /// <returns>The error.</returns>
    public static AppError RangePublisherNotStored()
    {
        return AppErrorFactory.Conflict("A source of the range names a publisher the store does not hold.");
    }
}
