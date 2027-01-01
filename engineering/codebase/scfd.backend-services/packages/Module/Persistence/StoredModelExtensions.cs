using WoD.Sdk.Beta.Be.Scfd.Extraction;
using Capture = WoD.Sdk.Beta.Be.Scfd.Collection.Readers.Capture;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

/// <summary>Removes U+0000 from the models the store is given, through <see cref="StoredText"/>.</summary>
internal static class StoredModelExtensions
{
    /// <summary>Removes the character from every text a capture's row stores.</summary>
    internal static Capture WithoutNul(this Capture capture)
    {
        return capture with
        {
            ExternalKey = StoredText.Clean(capture.ExternalKey), Url = StoredText.Clean(capture.Url),
            RequestUrl = StoredText.Clean(capture.RequestUrl), FinalUrl = StoredText.Clean(capture.FinalUrl),
            OriginKey = StoredText.Clean(capture.OriginKey), Locale = StoredText.Clean(capture.Locale),
            ContentType = StoredText.Clean(capture.ContentType), Warnings = [.. capture.Warnings.Select(warning => StoredText.Clean(warning))],
        };
    }

    /// <summary>Removes the character from every text of an envelope, nested fields included.</summary>
    internal static PostEnvelope WithoutNul(this PostEnvelope envelope)
    {
        string json = StoreJson.Write(envelope);
        string clean = StoredText.CleanJson(json);

        return clean.Length == json.Length ? envelope : StoreJson.Read(clean, envelope);
    }
}
