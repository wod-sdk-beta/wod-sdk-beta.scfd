using WoD.Sdk.Beta.Be.Platforms.Enums;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Testing.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Testing.Posts;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using OcharoFashionFilter = WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoFashionFilter;
using OcharoContentSourceRegistry = WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoContentSourceRegistry;

namespace ScfdAdapters.Tests.Unit;

/// <summary>The gates a code declaration passes, for every registry the host declares sources from.</summary>
public sealed class DeclaredContentSourceGateTests
{
    [Fact]
    public async Task Every_declaration_of_the_ocharo_registry_passes_the_gates()
    {
        var registry = new FakeRegistrationBroker();
        var declarations = new FakeContentSourceDeclarations(registry);
        var data = OcharoContentSourceRegistry.Current;

        Value(await NewOcharo(registry, declarations).EnsureAsync(includeInstagram: true, contentPublisherIds: OcharoPublisherIds(data)));

        var sources = Value(await registry.ListContentSourcesAsync());

        declarations.Declared
            .Select(declaration => declaration.Spec.PlatformInstanceType).Distinct()
            .Should().Contain([PlatformInstanceType.Other, PlatformInstanceType.Telegram, PlatformInstanceType.Instagram]);
        declarations.Declared.Should().HaveCount(sources.Count, "every source the registry set up came through the gates");
        PassTheGates(declarations.Declared);
    }

    [Fact]
    public async Task The_teplo_fest_and_store_instagram_sources_are_declared_by_code_under_the_teplo_publisher_and_pass_the_gates()
    {
        var registry = new FakeRegistrationBroker();
        var declarations = new FakeContentSourceDeclarations(registry);

        Value(await NewOcharo(registry, declarations).EnsureAsync(includeInstagram: true, contentPublisherIds: ["teplo"]));

        var publisher = Value(await registry.ListContentPublishersAsync()).Should().ContainSingle(item => item.Key == "teplo").Subject;
        var sources = Value(await registry.ListContentSourcesAsync());

        foreach (string handle in new[] { "teplofest", "teplostore_2022" })
        {
            var declaration = declarations.Declared.Should().ContainSingle(item => item.Spec.Url.AbsolutePath.Trim('/') == handle).Subject;

            declaration.Spec.PlatformInstanceType.Should().Be(PlatformInstanceType.Instagram);
            declaration.RobotsPolicyType.Should().Be(RobotsPolicyType.Obey);
            declaration.ModelProcessingModeType.Should().Be(ModelProcessingModeType.Off);
            declaration.Spec.ContentPublisherKey.Value.Should().Be(publisher.Key);
            sources.Should().ContainSingle(source => source.PlatformInstanceType == PlatformInstanceType.Instagram && source.Url.AbsolutePath.Trim('/') == handle);
        }

        PassTheGates(declarations.Declared);
    }

    [Fact]
    public async Task Instagram_sources_are_declared_only_when_the_setup_asks_for_instagram()
    {
        var withoutInstagram = new FakeRegistrationBroker();
        var withoutDeclarations = new FakeContentSourceDeclarations(withoutInstagram);

        Value(await NewOcharo(withoutInstagram, withoutDeclarations).EnsureAsync());

        withoutDeclarations.Declared.Should().NotBeEmpty().And.NotContain(declaration => declaration.Spec.PlatformInstanceType == PlatformInstanceType.Instagram);

        var withInstagram = new FakeRegistrationBroker();
        var declarations = new FakeContentSourceDeclarations(withInstagram);

        Value(await NewOcharo(withInstagram, declarations).EnsureAsync(includeInstagram: true));

        declarations.Declared.Where(declaration => declaration.Spec.PlatformInstanceType == PlatformInstanceType.Instagram).Select(declaration => declaration.Spec.Url.AbsolutePath.Trim('/'))
            .Should().Contain(["teplofest", "teplostore_2022"], "Teplo Fest and Teplo Store are in the default Instagram set")
            .And.NotContain("teplomarket_", "Teplo Market is selected by its publisher alone");
        PassTheGates(declarations.Declared);
    }

    [Fact]
    public async Task Every_declaration_of_every_marketplace_profile_passes_the_gates()
    {
        MarketplaceProfiles.All.Should().NotBeEmpty();

        foreach (MarketplaceProfile profile in MarketplaceProfiles.All)
        {
            var registry = new FakeRegistrationBroker();
            var declarations = new FakeContentSourceDeclarations(registry);

            Value(await NewMarketplace(registry, declarations).EnsureAsync(profile));

            var sources = Value(await registry.ListContentSourcesAsync());

            declarations.Declared.Should().NotBeEmpty(profile.Key);
            declarations.Declared.Should().HaveCount(sources.Count, $"every source the {profile.Key} profile set up came through the gates");
            PassTheGates(declarations.Declared);
        }
    }

    [Theory]
    [InlineData("publisher-naming")]
    public async Task Ocharo_setup_fails_naming_the_source_and_the_rule_when_a_declaration_breaks_a_gate(string rule)
    {
        var registry = new FakeRegistrationBroker();
        var declarations = new FakeContentSourceDeclarations(registry) { Rewrite = declaration => Break(rule, declaration) };
        var data = OcharoContentSourceRegistry.Current;
        var route = data.Routes(includeInstagram: false, new HashSet<string> { "afisha" }).First();
        var spec = OcharoContentSourceProvisioner.SpecOf(route)!;

        var failure = Error(await NewOcharo(registry, declarations).EnsureAsync(contentPublisherIds: ["afisha"]));

        failure.Type.Should().Be(rule == "publisher-naming" ? AppErrorType.NotFound : AppErrorType.Validation);
        failure.Message.Should().Contain($"'{spec.Key}'").And.Contain($"'{rule}'");
        declarations.Declared.Should().BeEmpty();
        Value(await registry.ListContentSourcesAsync()).Should().BeEmpty("a refused declaration writes nothing");
    }

    [Theory]
    [InlineData("publisher-naming")]
    public async Task Marketplace_setup_fails_naming_the_source_and_the_rule_when_a_declaration_breaks_a_gate(string rule)
    {
        var registry = new FakeRegistrationBroker();
        var declarations = new FakeContentSourceDeclarations(registry) { Rewrite = declaration => Break(rule, declaration) };
        MarketplaceSite site = MarketplaceProfiles.Haven.Searches[0].Site;
        var spec = MarketplaceProvisioner.SpecOf(site);
        string key = spec.Key.Value;

        var failure = Error(await NewMarketplace(registry, declarations).EnsureAsync(MarketplaceProfiles.Haven));

        failure.Type.Should().Be(rule == "publisher-naming" ? AppErrorType.NotFound : AppErrorType.Validation);
        failure.Message.Should().Contain($"'{key}'").And.Contain($"'{rule}'");
        declarations.Declared.Should().BeEmpty();
        Value(await registry.ListContentSourcesAsync()).Should().BeEmpty("a refused declaration writes nothing");
    }

    /// <summary>Stands in for a registry whose code declares a source that breaks the rule.</summary>
    private static ContentSourceRegistration Break(string rule, ContentSourceRegistration declaration) => rule switch
    {
        "publisher-naming" => declaration with { Spec = declaration.Spec with { ContentPublisherKey = new OrganizationKey("undeclared_publisher") } },
        _ => throw new ArgumentOutOfRangeException(nameof(rule), rule, "Not a declaration rule."),
    };

    private static void PassTheGates(IReadOnlyList<ContentSourceRegistration> declared)
    {
        ContentSourceRegistrationChecks.DeclarationsValid(declared).Should().BeEmpty();
    }

    private static string[] OcharoPublisherIds(OcharoContentSourceRegistry data) =>
    [
        .. data.Routes(includeInstagram: true, data.ContentPublishers.Select(publisher => publisher.Id).ToHashSet(StringComparer.Ordinal))
            .Select(route => route.ContentPublisher.Id).Distinct(),
    ];

    private static OcharoContentSourceProvisioner NewOcharo(FakeRegistrationBroker registry, FakeContentSourceDeclarations declarations) =>
        new(registry, declarations, new FakeDeliveryBroker(new FakePostBroker(registry), registry, null, [new OcharoFashionFilter()]), registered: EverySource.Ocharo);

    private static MarketplaceProvisioner NewMarketplace(FakeRegistrationBroker registry, FakeContentSourceDeclarations declarations) =>
        new(registry, declarations, new FakeDeliveryBroker(new FakePostBroker(registry), registry, null, [new MarketplaceListingFilter()]), registered: EverySource.Marketplace);

    private static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success
        ? success.Value : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);

    private static AppError Error<T>(Result<T> result) where T : notnull => result is Result<T>.Failure failure
        ? failure.Error : throw new Xunit.Sdk.XunitException("Expected a failure.");
}
