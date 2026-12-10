namespace WoW.Two.Sdk.Beta.Be.Scfd.Extraction;

/// <summary>Holds the names of the base envelope and the consumer schemas mapped from it.</summary>
public static class PostEnvelopeConstants
{
    /// <summary>Holds the base envelope's schema.</summary>
    public const string Schema = "wod.post.v1";

    /// <summary>Holds the event schema Events registers, mapped from <c>extras.schemaOrg</c>.</summary>
    public const string EventSchema = "wod.event.v1";

    /// <summary>Holds the housing listing schema carried in <c>extras.listing</c>.</summary>
    public const string ListingSchema = "wod.listing.v1";
}
