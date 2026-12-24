using WoD.Sdk.Beta.Be.Scfd.Hosting.Sources.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Sources;

/// <summary>Holds the <c>Scfd:Sources</c> settings of a host.</summary>
public sealed class ScfdSourcesSettings
{
    /// <summary>Holds the configuration section.</summary>
    public const string SectionName = "Scfd:Sources";

    /// <summary>Gets or sets the audience the host serves; an unset key is <c>internal</c>.</summary>
    public ContentSourceAudienceType Audience { get; set; }

    /// <summary>Reads the audience while the host is composed, before any options exist.</summary>
    /// <remarks>An unknown value reads as <c>Public</c>, which composes the least; the settings rule refuses it.</remarks>
    /// <param name="configuration">The host's configuration.</param>
    public static ContentSourceAudienceType ReadAudience(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        if (configuration[SectionName + ":" + nameof(Audience)] is not { } value)
            return ContentSourceAudienceType.Internal;

        return Enum.TryParse(value, ignoreCase: true, out ContentSourceAudienceType audience) && Enum.IsDefined(audience)
            ? audience
            : ContentSourceAudienceType.Public;
    }
}
