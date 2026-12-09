using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Foundation.Validation;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Models;

namespace Scfd.Tests.Conformance.Registration;

/// <summary>The rules of the in-host publisher declaration, which the module and the fake share. No broker contract
/// carries it, so the client has no form here.</summary>
public abstract class PostPublisherDeclarationRules
{
    /// <summary>Gets the registry the declared publishers are listed through.</summary>
    protected abstract IRegistrationBroker Broker { get; }

    /// <summary>Declares a publisher through the form under test.</summary>
    protected abstract Task<Result<PostPublisherModel>> DeclareAsync(PostPublisherSpec spec);

    /// <summary>A publisher's name is unique whatever its case, so declaring it again returns it.</summary>
    [Fact]
    public async Task DeclarePostPublisher_ShouldReturnTheSamePublisher_WhenTheNameRepeatsInAnyCase()
    {
        var unique = Unique();
        var publisher = Value(await DeclareAsync(new PostPublisherSpec
        {
            Logo = PostPublisherTestLogo.Svg,
            Key = $"afisha_{unique}", Name = $"Afisha {unique}", Description = "Tashkent's listings",
        }));
        var again = Value(await DeclareAsync(new PostPublisherSpec
        {
            Logo = PostPublisherTestLogo.Svg,
            Key = $"other_{unique}", Name = $"AFISHA {unique}".ToUpperInvariant(),
            Description = "Another description.",
        }));

        publisher.Should().Match<PostPublisherModel>(value => value.Name == $"Afisha {unique}"
            && value.Description == "Tashkent's listings" && value.IsRegistered && value.UpdatedAt == value.CreatedAt);
        again.Should().BeEquivalentTo(publisher);
        Value(await Broker.ListPostPublishersAsync()).Should().ContainSingle(item => item.Id == publisher.Id).Which.Should().BeEquivalentTo(publisher);
    }

    /// <summary>A declaration without a key, or with a blank one, is refused and declares nothing.</summary>
    [Fact]
    public async Task DeclarePostPublisher_ShouldFail_WhenTheKeyIsMissingOrBlank()
    {
        var name = "Keyless " + Unique();

        foreach (var key in new[] { null, string.Empty, " " })
            Error(await DeclareAsync(new PostPublisherSpec { Logo = PostPublisherTestLogo.Svg, Key = key!, Name = name, Description = "A test publisher." }))
                .Type.Should().Be(AppErrorType.Validation);
        Value(await Broker.ListPostPublishersAsync()).Should().NotContain(publisher => publisher.Name == name);
    }

    /// <summary>A stated key identifies the publisher: declaring it again returns its holder under any name, and a taken
    /// name still returns the publisher that holds it.</summary>
    [Fact]
    public async Task DeclarePostPublisher_ShouldReturnTheHolder_WhenTheKeyOrTheNameIsTaken()
    {
        var unique = Unique();
        var publisher = Value(await DeclareAsync(new PostPublisherSpec { Logo = PostPublisherTestLogo.Svg, Key = $"keyed_{unique}", Name = $"Keyed {unique}x", Description = "A test publisher." }));

        var byKey = Value(await DeclareAsync(new PostPublisherSpec { Logo = PostPublisherTestLogo.Svg, Key = publisher.Key, Name = $"Renamed {unique}", Description = "A test publisher." }));
        var byName = Value(await DeclareAsync(new PostPublisherSpec { Logo = PostPublisherTestLogo.Svg, Key = $"free_{unique}", Name = publisher.Name, Description = "A test publisher." }));
        var other = Value(await DeclareAsync(new PostPublisherSpec { Logo = PostPublisherTestLogo.Svg, Key = $"other_{unique}", Name = $"Other {unique}", Description = "Another publisher." }));
        var byBoth = Value(await DeclareAsync(new PostPublisherSpec { Logo = PostPublisherTestLogo.Svg, Key = publisher.Key, Name = other.Name, Description = "A revised description." }));

        publisher.Key.Should().Be($"keyed_{unique}");
        byKey.Should().BeEquivalentTo(publisher);
        byName.Should().BeEquivalentTo(publisher);
        byBoth.Should().BeEquivalentTo(publisher);
        Value(await Broker.ListPostPublishersAsync()).Should().ContainSingle(item => item.Key == publisher.Key).Which.Id.Should().Be(publisher.Id);
    }

    [Fact]
    public async Task DeclarePostPublisher_ShouldRejectNoncanonicalFields()
    {
        var key = "publisher_" + Unique();
        var result = await DeclareAsync(new PostPublisherSpec
        {
            Key = key.ToUpperInvariant(),
            Name = " Test publisher",
            Description = "A test publisher. ",
            Logo = PostPublisherTestLogo.Svg,
        });

        var error = Error(result).Should().BeOfType<ValidationError>().Which;
        error.Failures.Select(failure => failure.Property).Should()
            .BeEquivalentTo(new[] { nameof(PostPublisherSpec.Key), nameof(PostPublisherSpec.Name), nameof(PostPublisherSpec.Description) });
        Value(await Broker.ListPostPublishersAsync()).Should().NotContain(publisher => publisher.Key == key);
    }

    /// <summary>A blank name, a key that is not lowercase snake_case or is too long, or a long description is refused.</summary>
    [Fact]
    public async Task DeclarePostPublisher_ShouldFail_WhenThePublisherIsMalformed()
    {
        Error(await DeclareAsync(new PostPublisherSpec { Logo = PostPublisherTestLogo.Svg, Key = "blank_name", Name = "  ", Description = "A test publisher." }))
            .Type.Should().Be(AppErrorType.Validation);
        Error(await DeclareAsync(new PostPublisherSpec
        {
            Logo = PostPublisherTestLogo.Svg,
            Key = "long_description", Name = "Long", Description = new string('d', PostPublisherConstants.MaxDescriptionLength + 1),
        })).Type.Should().Be(AppErrorType.Validation);
        foreach (var key in new[] { "ocharo.afisha", "two words", "afisha-uz", "ocharo/afisha", "_afisha", "afisha_", "afisha__uz", new string('k', PostPublisherConstants.MaxKeyLength + 1) })
            Error(await DeclareAsync(new PostPublisherSpec { Logo = PostPublisherTestLogo.Svg, Name = "Malformed " + Unique(), Key = key, Description = "A test publisher." }))
                .Type.Should().Be(AppErrorType.Validation, key);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DeclarePostPublisher_ShouldFail_WhenTheLogoIsMissingOrEmpty(bool missing)
    {
        var key = $"logo_{Unique()}";
        var logo = missing ? null : PostPublisherTestLogo.Svg with { Content = ReadOnlyMemory<byte>.Empty };

        Error(await DeclareAsync(new PostPublisherSpec
        {
            Logo = logo!,
            Key = key,
            Name = key,
            Description = "A test publisher.",
        })).Type.Should().Be(AppErrorType.Validation);

        Value(await Broker.ListPostPublishersAsync()).Should().NotContain(publisher => publisher.Key == key);
    }

    /// <summary>A publisher says what it is: a blank description is refused, never stored as none.</summary>
    [Fact]
    public async Task DeclarePostPublisher_ShouldFail_WhenTheDescriptionIsBlank()
    {
        foreach (var description in new[] { "", "   ", "\t\n" })
            Error(await DeclareAsync(new PostPublisherSpec { Logo = PostPublisherTestLogo.Svg, Key = "blank_" + Unique(), Name = "Blank " + Unique(), Description = description }))
                .Type.Should().Be(AppErrorType.Validation, "the description is {0}", description.Length == 0 ? "empty" : "blank");
    }

    /// <summary>A publisher's strings take a value as long as their column and refuse a longer one.</summary>
    [Fact]
    public async Task DeclarePostPublisher_ShouldHoldEveryStringToItsColumnBound()
    {
        var name = Unique().PadRight(PostPublisherConstants.MaxNameLength, 'n');
        var description = new string('d', PostPublisherConstants.MaxDescriptionLength);
        var key = Unique().PadRight(PostPublisherConstants.MaxKeyLength, 'k');

        var publisher = Value(await DeclareAsync(new PostPublisherSpec { Logo = PostPublisherTestLogo.Svg, Key = key, Name = name, Description = description }));

        (publisher.Key, publisher.Name, publisher.Description).Should().Be((key, name, description));
        Error(await DeclareAsync(new PostPublisherSpec { Logo = PostPublisherTestLogo.Svg, Key = "over_" + Unique(), Name = name + "n", Description = "A test publisher." }))
            .Type.Should().Be(AppErrorType.Validation);
    }

    private static string Unique() => Guid.NewGuid().ToString("N")[..12];

    private static T Value<T>(Result<T> result) where T : notnull => result.ValueOrThrow();

    private static AppError Error<T>(Result<T> result) where T : notnull => result.Should().BeOfType<Result<T>.Failure>().Which.Error;
}

/// <summary>The declaration rules over the module's PostgreSQL store.</summary>
public sealed class ModulePostPublisherDeclarationTests : PostPublisherDeclarationRules, IClassFixture<ModuleFixture>, IDisposable
{
    private readonly AsyncServiceScope scope;

    public ModulePostPublisherDeclarationTests(ModuleFixture fixture) => scope = fixture.Services.CreateAsyncScope();

    protected override IRegistrationBroker Broker => scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();

    protected override Task<Result<PostPublisherModel>> DeclareAsync(PostPublisherSpec spec) =>
        scope.ServiceProvider.GetRequiredService<IPostPublisherDeclarations>().DeclarePostPublisherAsync(spec);

    public void Dispose() => scope.Dispose();
}

/// <summary>The same rules over the test kit's fake, which the provisioners' unit tests declare through.</summary>
public sealed class FakePostPublisherDeclarationTests : PostPublisherDeclarationRules
{
    private readonly FakeRegistrationBroker registry = new(TimeProvider.System);

    protected override IRegistrationBroker Broker => registry;

    protected override Task<Result<PostPublisherModel>> DeclareAsync(PostPublisherSpec spec) => registry.DeclarePostPublisherAsync(spec);
}
