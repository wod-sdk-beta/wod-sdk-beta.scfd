using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using OcharoFashionFilter = WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoFashionFilter;
using OcharoPostSourceRegistry = WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoPostSourceRegistry;

namespace ScfdAdapters.Tests.Unit;

/// <summary>The gates a code declaration passes (<c>publisher-naming</c>, <c>robots-ignore</c>, <c>capability-policy</c>), for every
/// registry the host declares sources from: the Ocharo registry and the marketplace profiles are the two, and the instance catalogs
/// reach them through their provisioners. A provisioner's setup is the boot path: it fails with the refusal's source and rule.</summary>
public sealed class DeclaredPostSourceGateTests
{
    [Fact]
    public async Task Every_declaration_of_the_ocharo_registry_passes_the_gates()
    {
        var registry = new FakeRegistrationBroker();
        var declarations = new FakePostSourceDeclarations(registry);
        var data = OcharoPostSourceRegistry.Current;

        Value(await NewOcharo(registry, declarations).EnsureAsync(includeInstagram: true, postPublisherIds: OcharoPublisherIds(data)));

        var sources = Value(await registry.ListPostSourcesAsync());

        declarations.Declared
            .Select(declaration => PostSourceSpecLegacy.FamilyOf(declaration.Spec, declaration.Permission)).Distinct()
            .Should().Contain([PostSourceFamily.Site, PostSourceFamily.Telegram, PostSourceFamily.Instagram]);
        declarations.Declared.Should().HaveCount(sources.Count, "every source the registry set up came through the gates");
        PassTheGates(declarations.Declared);
    }

    [Fact]
    public async Task The_teplo_fest_and_store_instagram_sources_are_declared_by_code_under_the_teplo_publisher_and_pass_the_gates()
    {
        var registry = new FakeRegistrationBroker();
        var declarations = new FakePostSourceDeclarations(registry);

        Value(await NewOcharo(registry, declarations).EnsureAsync(includeInstagram: true, postPublisherIds: ["teplo"]));

        var publisher = Value(await registry.ListPostPublishersAsync()).Should().ContainSingle(item => item.Key == "teplo").Subject;
        var sources = Value(await registry.ListPostSourcesAsync());

        foreach (string handle in new[] { "teplofest", "teplostore_2022" })
        {
            var declaration = declarations.Declared.Should().ContainSingle(item => PostSourceSpecLegacy.HandleOf(item.Spec) == handle).Subject;

            PostSourceSpecLegacy.FamilyOf(declaration.Spec, declaration.Permission)
                .Should().Be(PostSourceFamily.Instagram);
            PostSourceSpecLegacy.PostureOf(declaration.Spec, declaration.Permission)
                .Should().Be(PostSourcePosture.Official);
            declaration.RobotsPolicyType.Should().Be(RobotsPolicyType.Obey);
            declaration.ModelProcessingModeType.Should().Be(ModelProcessingModeType.Off);
            declaration.CheckPolicy.Should().Be("none");
            declaration.PostPublisherId.Should().Be(publisher.Id);
            sources.Should().ContainSingle(source => source.Family == PostSourceFamily.Instagram && source.Handle == handle);
        }

        PassTheGates(declarations.Declared);
    }

    [Fact]
    public async Task Instagram_sources_are_declared_only_when_the_setup_asks_for_instagram()
    {
        var withoutInstagram = new FakeRegistrationBroker();
        var withoutDeclarations = new FakePostSourceDeclarations(withoutInstagram);

        Value(await NewOcharo(withoutInstagram, withoutDeclarations).EnsureAsync());

        withoutDeclarations.Declared.Should().NotBeEmpty().And.NotContain(declaration => PostSourceSpecLegacy.FamilyOf(declaration.Spec, declaration.Permission) == PostSourceFamily.Instagram);

        var withInstagram = new FakeRegistrationBroker();
        var declarations = new FakePostSourceDeclarations(withInstagram);

        Value(await NewOcharo(withInstagram, declarations).EnsureAsync(includeInstagram: true));

        declarations.Declared.Where(declaration => PostSourceSpecLegacy.FamilyOf(declaration.Spec, declaration.Permission) == PostSourceFamily.Instagram).Select(declaration => PostSourceSpecLegacy.HandleOf(declaration.Spec))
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
            var declarations = new FakePostSourceDeclarations(registry);

            Value(await NewMarketplace(registry, declarations).EnsureAsync(profile));

            var sources = Value(await registry.ListPostSourcesAsync());

            declarations.Declared.Should().NotBeEmpty(profile.Key);
            declarations.Declared.Should().HaveCount(sources.Count, $"every source the {profile.Key} profile set up came through the gates");
            PassTheGates(declarations.Declared);
        }
    }

    [Theory]
    [InlineData("publisher-naming")]
    [InlineData("robots-ignore")]
    [InlineData("capability-policy")]
    public async Task Ocharo_setup_fails_naming_the_source_and_the_rule_when_a_declaration_breaks_a_gate(string rule)
    {
        var registry = new FakeRegistrationBroker();
        var declarations = new FakePostSourceDeclarations(registry) { Rewrite = declaration => Break(rule, declaration) };
        var data = OcharoPostSourceRegistry.Current;
        var route = data.Routes(includeInstagram: false, new HashSet<string> { "afisha" }).First();
        OcharoPostSourceRegistry.TryReadHandle(route.Profile.Family, route.Channel.PipelineUrl, out string handle).Should().BeTrue();

        var failure = Error(await NewOcharo(registry, declarations).EnsureAsync(postPublisherIds: ["afisha"]));

        failure.Type.Should().Be(AppErrorType.Validation);
        failure.Message.Should().Contain($"'{RegistrationRules.SourceKey(PostSourceFamily.Page, handle)}'").And.Contain($"'{rule}'");
        declarations.Declared.Should().BeEmpty();
        Value(await registry.ListPostSourcesAsync()).Should().BeEmpty("a refused declaration writes nothing");
    }

    [Theory]
    [InlineData("publisher-naming")]
    [InlineData("robots-ignore")]
    [InlineData("capability-policy")]
    public async Task Marketplace_setup_fails_naming_the_source_and_the_rule_when_a_declaration_breaks_a_gate(string rule)
    {
        var registry = new FakeRegistrationBroker();
        var declarations = new FakePostSourceDeclarations(registry) { Rewrite = declaration => Break(rule, declaration) };
        MarketplaceSite site = MarketplaceProfiles.Haven.Searches[0].Site;
        string handle = RegistrationRules.NormalizeHandle(MarketplaceProvisioner.FamilyOf(site), site.Handle).Handle!;

        var failure = Error(await NewMarketplace(registry, declarations).EnsureAsync(MarketplaceProfiles.Haven));

        failure.Type.Should().Be(AppErrorType.Validation);
        failure.Message.Should().Contain($"'{RegistrationRules.SourceKey(MarketplaceProvisioner.FamilyOf(site), handle)}'").And.Contain($"'{rule}'");
        declarations.Declared.Should().BeEmpty();
        Value(await registry.ListPostSourcesAsync()).Should().BeEmpty("a refused declaration writes nothing");
    }

    /// <summary>Stands in for a registry whose code declares a source that breaks the rule.</summary>
    private static PostSourceRegistration Break(string rule, PostSourceRegistration declaration) => rule switch
    {
        "publisher-naming" => declaration with { PostPublisherId = Guid.Empty },
        "robots-ignore" => declaration with { RobotsPolicyType = RobotsPolicyType.Ignore },
        "capability-policy" => declaration with { CapabilityPolicy = new CapabilityPolicy { MonthUsd = -1 } },
        _ => throw new ArgumentOutOfRangeException(nameof(rule), rule, "Not a declaration rule."),
    };

    private static void PassTheGates(IReadOnlyList<PostSourceRegistration> declared)
    {
        foreach (PostSourceRegistration declaration in declared)
        {
            var (handle, handleError) = RegistrationRules.NormalizeHandle(PostSourceSpecLegacy.FamilyOf(declaration.Spec, declaration.Permission), PostSourceSpecLegacy.HandleOf(declaration.Spec));

            handleError.Should().BeNull(PostSourceSpecLegacy.HandleOf(declaration.Spec));
            RegistrationRules.ValidateDeclaredPostSource(declaration, handle!).Should().BeNull(RegistrationRules.SourceKey(PostSourceSpecLegacy.FamilyOf(declaration.Spec, declaration.Permission), handle!));
        }
    }

    private static string[] OcharoPublisherIds(OcharoPostSourceRegistry data) =>
    [
        .. data.Routes(includeInstagram: true, data.PostPublishers.Select(publisher => publisher.Id).ToHashSet(StringComparer.Ordinal))
            .Select(route => route.PostPublisher.Id).Distinct(),
    ];

    private static OcharoPostSourceProvisioner NewOcharo(FakeRegistrationBroker registry, FakePostSourceDeclarations declarations) =>
        new(registry, declarations, new FakeDeliveryBroker(new FakePostBroker(registry), registry, null, [new OcharoFashionFilter()]));

    private static MarketplaceProvisioner NewMarketplace(FakeRegistrationBroker registry, FakePostSourceDeclarations declarations) =>
        new(registry, declarations, new FakeDeliveryBroker(new FakePostBroker(registry), registry, null, [new MarketplaceListingFilter()]));

    private static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success
        ? success.Value : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);

    private static AppError Error<T>(Result<T> result) where T : notnull => result is Result<T>.Failure failure
        ? failure.Error : throw new Xunit.Sdk.XunitException("Expected a failure.");
}
