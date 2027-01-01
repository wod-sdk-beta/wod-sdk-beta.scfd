using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Scfd.Api.Configurations;
using WoD.Sdk.Beta.Be.Scfd.Module;

namespace Scfd.Tests.Unit.Configurations;

/// <summary>Holds <c>Scfd:Assets:Files:SyncTimeout</c> to a time a Files call can take.</summary>
public sealed class FilesSyncTimeoutConfigurationTests
{
    private const string Key = "Scfd:Assets:Files:SyncTimeout";

    [Theory]
    [InlineData(null, 30)]
    [InlineData("00:00:05", 5)]
    [InlineData("00:01:40", 100)]
    public void Configure_ShouldBoundAFilesCallOfTheSync_ByTheSettingOrThirtySeconds(string? value, int seconds)
    {
        Read(value).SyncFilesTimeout.Should().Be(TimeSpan.FromSeconds(seconds));
    }

    [Theory]
    [InlineData("00:00:00")]
    [InlineData("-00:00:01")]
    [InlineData("00:01:41")]
    public void Configure_ShouldRefuseATime_ThatNoFilesCallCanTake(string value)
    {
        var read = () => Read(value);

        read.Should().Throw<OptionsValidationException>().WithMessage($"*{Key}*");
    }

    private static ScfdModuleOptions Read(string? value)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(Program).Assembly.GetName().Name, EnvironmentName = "Development",
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DB_CONNECTION"] = "Host=127.0.0.1;Port=1;Database=unreachable;Username=synthetic", [Key] = value,
        });
        builder.Configure();
        using var provider = builder.Services.BuildServiceProvider();

        return provider.GetRequiredService<IOptions<ScfdModuleOptions>>().Value;
    }
}
