using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Challenges;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;

namespace Scfd.Collection.Tests.Unit.Fetching;

/// <summary>Checks that a registry's detectors read behind the generic one, once each, and that a page only they flag pauses
/// the host.</summary>
public sealed class ChallengeDetectorCompositionTests
{
    private const string Denied = "<html><head><title>Access denied</title></head><body></body></html>";

    [Fact]
    public void AddChallengeDetector_ShouldAskTheAddedDetector_WhenTheGenericOneFindsContent()
    {
        using var provider = Provider(services => { services.AddSourceCollection(); services.AddChallengeDetector<HostDetector>(); });

        ChallengeVerdict? verdict = provider.GetRequiredService<IChallengeDetector>().Detect(Probe(200, Denied));

        verdict!.OutcomeType.Should().Be(FetchOutcomeType.Challenge);
        verdict.DetectorKey.Should().Be("test-host");
        new GenericChallengeDetector(TimeProvider.System).Detect(Probe(200, Denied)).Should().BeNull();
    }

    [Fact]
    public void AddChallengeDetector_ShouldKeepTheGenericVerdict_WhenBothDetectorsMatch()
    {
        using var provider = Provider(services => { services.AddSourceCollection(); services.AddChallengeDetector<HostDetector>(); });

        ChallengeVerdict? verdict = provider.GetRequiredService<IChallengeDetector>().Detect(Probe(429, Denied));

        verdict!.OutcomeType.Should().Be(FetchOutcomeType.RateLimited);
        verdict.DetectorKey.Should().Be("generic");
    }

    [Fact]
    public void AddChallengeDetector_ShouldAskATypeOnce_WhenItIsAddedTwice()
    {
        using var provider = Provider(services =>
        {
            services.AddSourceCollection();
            services.AddChallengeDetector<CountingDetector>();
            services.AddChallengeDetector(typeof(CountingDetector));
        });

        provider.GetRequiredService<IChallengeDetector>().Detect(Probe(200, "<html><body>content</body></html>")).Should().BeNull();

        provider.GetRequiredService<CountingDetector>().Calls.Should().Be(1);
    }

    [Fact]
    public void AddChallengeDetector_ShouldWork_WhenCalledBeforeAddSourceCollection()
    {
        using var provider = Provider(services => { services.AddChallengeDetector<HostDetector>(); services.AddSourceCollection(); });

        provider.GetRequiredService<IChallengeDetector>().Detect(Probe(200, Denied))!.DetectorKey.Should().Be("test-host");
    }

    [Fact]
    public void AddSourceCollection_ShouldKeepTheHostsOwnDetector_WhenTheHostRegisteredItFirst()
    {
        using var provider = Provider(services =>
        {
            services.AddSingleton<IChallengeDetector, SilentDetector>();
            services.AddSourceCollection();
            services.AddChallengeDetector<HostDetector>();
        });

        provider.GetRequiredService<IChallengeDetector>().Should().BeOfType<SilentDetector>();
    }

    [Theory]
    [InlineData(typeof(string))]
    [InlineData(typeof(IChallengeDetector))]
    public void AddChallengeDetector_ShouldRejectATypeThatIsNotAConcreteDetector(Type type)
    {
        var add = () => new ServiceCollection().AddChallengeDetector(type);

        add.Should().Throw<ArgumentException>();
    }

    [Fact]
    public async Task Fetch_ShouldPauseTheHost_WhenOnlyAnAddedDetectorFlagsThePage()
    {
        using var provider = Provider(services => { services.AddSourceCollection(); services.AddChallengeDetector<HostDetector>(); });
        var host = new FetchTestHost { Challenges = provider.GetRequiredService<IChallengeDetector>() };
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: Denied));

        FetchResponse response = await host.Fetcher.FetchAsync(new FetchRequest { Uri = new Uri("https://example.com/ad/1"), RobotsPolicyType = RobotsPolicyType.Ignore });

        response.OutcomeType.Should().Be(FetchOutcomeType.Challenge);
        response.ChallengeType.Should().Be(ChallengeType.CaptchaOther);
        host.Hosts.State.PauseReason.Should().Be(nameof(FetchOutcomeType.Challenge));
        host.Hosts.State.PausedUntil.Should().BeAfter(host.Clock.Now);
    }

    private static ServiceProvider Provider(Action<IServiceCollection> register)
    {
        var services = new ServiceCollection();
        register(services);
        return services.BuildServiceProvider();
    }

    private static ChallengeProbe Probe(int status, string body) => new()
    {
        RequestUri = new Uri("https://example.com/ad/1"), FinalUri = new Uri("https://example.com/ad/1"),
        StatusCode = status, ContentType = "text/html", Body = body,
    };

    private sealed class HostDetector : IChallengeDetector
    {
        public string Key => "test-host";

        public ChallengeVerdict? Detect(ChallengeProbe probe) =>
            probe.FinalUri.IdnHost == "example.com" && probe.Body.Contains("<title>Access denied</title>", StringComparison.Ordinal)
                ? new() { OutcomeType = FetchOutcomeType.Challenge, Type = ChallengeType.CaptchaOther, DetectorKey = Key, Evidence = "test_title" }
                : null;
    }

    private sealed class CountingDetector : IChallengeDetector
    {
        public int Calls { get; private set; }

        public string Key => "counting";

        public ChallengeVerdict? Detect(ChallengeProbe probe)
        {
            Calls++;
            return null;
        }
    }

    private sealed class SilentDetector : IChallengeDetector
    {
        public string Key => "silent";

        public ChallengeVerdict? Detect(ChallengeProbe probe) => null;
    }
}
