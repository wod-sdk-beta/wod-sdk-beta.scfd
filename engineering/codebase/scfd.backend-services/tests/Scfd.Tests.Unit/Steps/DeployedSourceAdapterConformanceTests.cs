using WoD.Sdk.Beta.Be.Platforms.Enums;
using System.Reflection;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Testing.Steps;

namespace Scfd.Tests.Unit.Steps;

/// <summary>Names the registered adapter a conformance case covers, so the completeness guard can list the cases.</summary>
/// <param name="key">The covered adapter's key.</param>
[AttributeUsage(AttributeTargets.Class)]
public sealed class CoversAdapterAttribute(string key) : Attribute
{
    /// <summary>Gets the covered adapter's key.</summary>
    public string Key { get; } = key;
}

/// <summary>Runs <see cref="SourceAdapterConformance"/> over one adapter of the deployed host.</summary>
public abstract class DeployedSourceAdapterConformanceTests(DeployedHost host) : SourceAdapterConformance, IClassFixture<DeployedHost>
{
    private string CoveredKey => GetType().GetCustomAttribute<CoversAdapterAttribute>()?.Key
        ?? throw new InvalidOperationException($"{GetType().Name} names no [CoversAdapter] key.");

    /// <inheritdoc />
    protected override ISourceAdapter Adapter => host.Adapters.Single(adapter => adapter.Key == CoveredKey);

    /// <inheritdoc />
    protected override IReadOnlyList<IStepBroker> Brokers => host.Brokers;

    /// <inheritdoc />
    protected override IReadOnlyList<ISourceAdapter> RegisteredAdapters => host.Adapters;

    /// <summary>Gets a registered web source at an address, read by a method.</summary>
    /// <param name="url">The source's address.</param>
    /// <param name="readMethod">How the source is read.</param>
    protected static ContentSourceModel Web(string url, ContentSourceReadMethod readMethod)
    {
        return new()
        {
            Id = Guid.CreateVersion7(),
            Key = "conformance_sample",
            PlatformInstanceType = PlatformInstanceType.Other,
            Url = new Uri(url),
            ReadMethod = readMethod,
            Name = "Conformance sample",
            ContentPublisherId = Guid.CreateVersion7(),

            RobotsPolicyType = WoD.Sdk.Beta.Be.Scfd.Collection.Fetching.RobotsPolicyType.Obey,
            RetentionClass = "standard",
            CapabilityPolicy = new CapabilityPolicy(),
            Status = ContentSourceStatus.Active,
            StateSinceUtc = DateTimeOffset.UnixEpoch,
            CreatedAtUtc = DateTimeOffset.UnixEpoch,
        };
    }
}

/// <summary>Runs the suite over the generic page adapter.</summary>
[CoversAdapter("generic-page")]
public sealed class GenericPageAdapterConformanceTests(DeployedHost host) : DeployedSourceAdapterConformanceTests(host)
{
    /// <inheritdoc />
    protected override IReadOnlyList<ContentSourceModel> Samples { get; } = [Web("https://news.example.org/", ContentSourceReadMethod.Page)];
}

/// <summary>Runs the suite over the generic sitemap adapter.</summary>
[CoversAdapter("generic-site")]
public sealed class GenericSiteAdapterConformanceTests(DeployedHost host) : DeployedSourceAdapterConformanceTests(host)
{
    /// <inheritdoc />
    protected override IReadOnlyList<ContentSourceModel> Samples { get; } = [Web("https://news.example.org/", ContentSourceReadMethod.Sitemap)];
}

/// <summary>Runs the suite over the generic feed adapter.</summary>
[CoversAdapter("generic-feed")]
public sealed class GenericFeedAdapterConformanceTests(DeployedHost host) : DeployedSourceAdapterConformanceTests(host)
{
    /// <inheritdoc />
    protected override IReadOnlyList<ContentSourceModel> Samples { get; } = [Web("https://news.example.org/feed.xml", ContentSourceReadMethod.Feed)];
}

/// <summary>Runs the suite over the Afisha adapter.</summary>
[CoversAdapter("afisha-uz")]
public sealed class AfishaAdapterConformanceTests(DeployedHost host) : DeployedSourceAdapterConformanceTests(host)
{
    /// <inheritdoc />
    protected override IReadOnlyList<ContentSourceModel> Samples { get; } = [Web("https://www.afisha.uz/", ContentSourceReadMethod.Page)];
}

/// <summary>Runs the suite over the OLX adapter.</summary>
[CoversAdapter("olx_uz_website")]
public sealed class OlxAdapterConformanceTests(DeployedHost host) : DeployedSourceAdapterConformanceTests(host)
{
    /// <inheritdoc />
    protected override IReadOnlyList<ContentSourceModel> Samples { get; } =
        [Web("https://www.olx.uz/", ContentSourceReadMethod.Page), Web("https://www.olx.uz/nedvizhimost/", ContentSourceReadMethod.Page)];
}
