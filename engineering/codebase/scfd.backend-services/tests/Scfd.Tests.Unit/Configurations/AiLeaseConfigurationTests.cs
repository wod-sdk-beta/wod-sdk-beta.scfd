using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Scfd.Api.Configurations;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace Scfd.Tests.Unit.Configurations;

/// <summary>The lease of a queue row beside the longest model call it must outlast.</summary>
public sealed class AiLeaseConfigurationTests
{
    // One call of the anthropic route lasts 3 tries of 60 s and waits of 1 s and 2 s; the slow route has 5 minutes a try.
    [Theory]
    [InlineData("00:03:02", "anthropic/m1", "2", false)]
    [InlineData("00:03:03", "anthropic/m1", "2", true)]
    [InlineData("00:01:00", "anthropic/m1", "0", true)]
    [InlineData("00:10:00", "anthropic/m1,slow/m2", "2", false)]
    [InlineData("00:15:03", "anthropic/m1,slow/m2", "2", true)]
    [InlineData("00:00:10", "nokey/m3", "2", true)]
    public void Host_ShouldRefuseALease_ThatARoutesCallOutlives(
        string lease,
        string routes,
        string retries,
        bool isValid)
    {
        using var services = Compose(lease, routes, retries);

        foreach (var (section, read) in new (string, Action)[]
                 {
                     (PostTagsConstants.SectionName, () => _ = services.GetRequiredService<IOptions<PostTagsOptions>>().Value),
                     (PostExtractionConstants.SectionName, () => _ = services.GetRequiredService<IOptions<PostExtractionOptions>>().Value),
                 })
            if (isValid)
                read.Should().NotThrow();
            else
                read.Should().Throw<OptionsValidationException>().Which.Failures.Should().ContainSingle()
                    .Which.Should().StartWith($"{section}:LeaseDuration must last at least one model call");
    }

    private static ServiceProvider Compose(
        string lease,
        string routes,
        string retries)
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        var settings = new Dictionary<string, string?>
        {
            [SharedAiConfiguration.EnabledSetting] = "true",
            ["DB_CONNECTION"] = "Host=unused;Database=unused",
            ["Ai:Module:RetriesPerModel"] = retries,
            ["Ai:Module:RetryDelay"] = "00:00:01",
            ["Ai:Providers:anthropic:ApiKey"] = "not-a-key",
            ["Ai:Providers:slow:Kind"] = "openai",
            ["Ai:Providers:slow:ApiKey"] = "not-a-key",
            ["Ai:Providers:slow:TimeoutSeconds"] = "300",
        };
        foreach (string section in new[] { PostTagsConstants.SectionName, PostExtractionConstants.SectionName })
        {
            settings[$"{section}:LeaseDuration"] = lease;
            foreach (var (index, route) in routes.Split(',').Index())
                settings[$"{section}:Models:{index}"] = route;
        }
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Services.AddScfd().Configure(options => options.ConnectionString = "Host=unused;Database=unused");
        builder.AddRentalTermsAi();
        builder.AddPostTagsAi();
        builder.AddPostExtractionAi();

        return builder.Services.BuildServiceProvider();
    }
}
