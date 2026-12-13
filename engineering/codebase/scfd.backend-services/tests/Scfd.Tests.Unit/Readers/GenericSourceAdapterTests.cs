using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Unit.Readers;

/// <summary>The generic adapter serves a web source of its read method and never an import-only one.</summary>
public sealed class GenericSourceAdapterTests
{
    [Theory]
    [InlineData(ContentSourceReadMethod.Page)]
    [InlineData(ContentSourceReadMethod.Sitemap)]
    [InlineData(ContentSourceReadMethod.Feed)]
    public void CanServe_ShouldServeTheSiteSource_AndRefuseTheImportSourceOfTheSameSite(ContentSourceReadMethod readMethod)
    {
        var adapter = new GenericSourceAdapter(readMethod);

        adapter.CanServe(Source("https://mstar.uz/", readMethod)).Should().BeTrue();
        adapter.CanServe(Source($"https://mstar.uz{PostSourceImportConstants.Path}", readMethod)).Should().BeFalse("an import source has nothing to read");
    }

    [Fact]
    public void CanServe_ShouldRefuseASourceOfAnotherReadMethodOrPlatform()
    {
        var adapter = new GenericSourceAdapter(ContentSourceReadMethod.Sitemap);

        adapter.CanServe(Source("https://mstar.uz/", ContentSourceReadMethod.Page)).Should().BeFalse();
        adapter.CanServe(Source("https://t.me/anons", ContentSourceReadMethod.Sitemap, PlatformInstanceType.Telegram)).Should().BeFalse();
    }

    private static PostSourceModel Source(string url, ContentSourceReadMethod readMethod, PlatformInstanceType platformInstanceType = PlatformInstanceType.Other) => new()
    {
        Id = Guid.NewGuid(), Key = "mstar_uz", Name = "mstar.uz", PostPublisherId = Guid.CreateVersion7(),
        PlatformInstanceType = platformInstanceType, Url = new Uri(url), ReadMethod = readMethod,
        RobotsPolicyType = RobotsPolicyType.Obey, RetentionClass = "standard", CapabilityPolicy = new(), Status = PostSourceStatus.Active,
        StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
    };
}
