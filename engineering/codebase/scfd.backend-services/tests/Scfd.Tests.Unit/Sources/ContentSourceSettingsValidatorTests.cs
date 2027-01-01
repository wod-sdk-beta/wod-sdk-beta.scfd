using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Validators;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Unit.Sources;

/// <summary>Checks that the settings validator refuses what the settings table refuses.</summary>
public sealed class ContentSourceSettingsValidatorTests
{
    private static readonly ContentSourceSettingsValidator Validator = new();

    [Theory]
    [InlineData("standard")]
    [InlineData("youtube")]
    [InlineData("meta")]
    [InlineData("x")]
    [InlineData("telegram")]
    [InlineData("intake")]
    public void Validate_ShouldAcceptEverySeededRetentionClass(string retentionClass)
    {
        Refused(Settings() with { RetentionClass = retentionClass }).Should().BeEmpty();
    }

    [Theory]
    [InlineData("forever")]
    [InlineData("Standard")]
    [InlineData("standard ")]
    public void Validate_ShouldRefuseAnUnknownRetentionClass(string retentionClass)
    {
        Refused(Settings() with { RetentionClass = retentionClass }).Should().Equal(nameof(ContentSourceSettingsEntity.RetentionClass));
    }

    [Theory]
    [InlineData("{")]
    [InlineData("standard")]
    [InlineData("{} {}")]
    [InlineData("{\"a\":\"\\u0000\"}")]
    [InlineData("{\"\\u0000\":1}")]
    [InlineData("[\"\\ud800\"]")]
    public void Validate_ShouldRefuseAPolicyTheStoreCannotHold(string policy)
    {
        Refused(Settings() with { CapabilityPolicy = policy }).Should().Equal(nameof(ContentSourceSettingsEntity.CapabilityPolicy));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"a\":[1,null,true,{\"b\":\"\\ud83d\\ude00\"},\"\\\\u0000\"]}")]
    public void Validate_ShouldAcceptAPolicyOfJson(string policy)
    {
        Refused(Settings() with { CapabilityPolicy = policy }).Should().BeEmpty();
    }

    [Fact]
    public void Validate_ShouldBoundTheCatalogKey_AndRefuseWhatIsNoText()
    {
        Refused(Settings() with { CatalogKey = null }).Should().BeEmpty();
        Refused(Settings() with { CatalogKey = new string('a', 200) }).Should().BeEmpty();

        foreach (var key in new[] { new string('a', 201), "a\0b", "a\ud800" })
            Refused(Settings() with { CatalogKey = key }).Should().Equal(nameof(ContentSourceSettingsEntity.CatalogKey));
    }

    private static IEnumerable<string> Refused(ContentSourceSettingsEntity settings)
    {
        return Validator.Validate(settings).Errors.Select(error => error.PropertyName);
    }

    private static ContentSourceSettingsEntity Settings()
    {
        return new()
        {
            Id = Guid.CreateVersion7(), ContentSourceId = Guid.CreateVersion7(),
            RobotsPolicyType = Enum.GetValues<RobotsPolicyType>()[0], RetentionClass = "standard",
            CapabilityPolicy = "{}",
            Status = ContentSourceStatus.Active, StateSince = DateTimeOffset.UnixEpoch, CreatedAt = DateTimeOffset.UnixEpoch,
        };
    }
}
