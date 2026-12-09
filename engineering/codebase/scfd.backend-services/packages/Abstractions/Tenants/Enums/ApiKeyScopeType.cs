using System.Text.Json.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Serialization;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Tenants.Enums;

/// <summary>Refers to what a tenant's API key may do.</summary>
/// <remarks>The wire strings are <see cref="ScfdScopeConstants.TenantScopes"/>; a tenant key never holds an operator
/// scope.</remarks>
[JsonConverter(typeof(PascalCaseEnumConverter<ApiKeyScopeType>))]
public enum ApiKeyScopeType
{
    /// <summary>Refers to reading pipelines.</summary>
    [JsonStringEnumMemberName("pipelines:read")]
    PipelinesRead,

    /// <summary>Refers to starting runs of pipelines.</summary>
    [JsonStringEnumMemberName("pipelines:run")]
    PipelinesRun,

    /// <summary>Refers to declaring and changing pipelines.</summary>
    [JsonStringEnumMemberName("pipelines:manage")]
    PipelinesManage,

    /// <summary>Refers to creating and changing subscriptions.</summary>
    [JsonStringEnumMemberName("subscriptions:manage")]
    SubscriptionsManage,

    /// <summary>Refers to reading a subscription's events.</summary>
    [JsonStringEnumMemberName("events:read")]
    EventsRead,

    /// <summary>Refers to submitting links.</summary>
    [JsonStringEnumMemberName("links:submit")]
    LinksSubmit,

    /// <summary>Refers to writing manual entries.</summary>
    [JsonStringEnumMemberName("entries:write")]
    EntriesWrite,

    /// <summary>Refers to reading posts.</summary>
    [JsonStringEnumMemberName("posts:read")]
    PostsRead,
}
