namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Instagram;

/// <summary>Holds the settings for the shared Instagram Graph API connection.</summary>
public sealed class InstagramOptions
{
    /// <summary>Gets or sets the Graph API origin.</summary>
    public string BaseAddress { get; set; } = "https://graph.facebook.com/";
    /// <summary>Gets or sets the operator's Facebook Login access token with approved Instagram access.</summary>
    public string AccessToken { get; set; } = string.Empty;
    /// <summary>Gets or sets the operator's Page-linked professional Instagram user ID.</summary>
    public string ProfessionalAccountId { get; set; } = string.Empty;
    /// <summary>Gets or sets the Graph API version.</summary>
    public string ApiVersion { get; set; } = string.Empty;
    /// <summary>Gets or sets the shared connection's request budget per rolling hour.</summary>
    public int RequestsPerHour { get; set; } = InstagramCollectionLimits.DefaultRequestsPerHour;
}
