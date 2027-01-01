using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using System.Text.Json;
using AwesomeAssertions;
using Scfd.Tests.Shared;
using Scfd.Api.Configurations;
using Scfd.Api.Marketplace;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Ai.Module;
using WoD.Sdk.Beta.Be.Ai.Prompts;
using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

namespace ScfdSources.Tests.E2E;

public sealed class RentalTermsPromptVerbTests
{
    private const string UnreachableDatabase = "Host=127.0.0.1;Port=1;Database=synthetic;Username=synthetic;Timeout=1";
    private const string ProviderSecret = "fixture-provider-key";
    private const string PrivateTemplate = "Synthetic private prompt";
    private const string AiEnabledSetting = "Scfd:Processing:Ai:Enabled";

    [Theory]
    [InlineData(null, null)]
    [InlineData("internal", "false")]
    [InlineData("public", "true")]
    public async Task Host_ShouldLeaveSharedAiOff_WhenNotInternalAndExplicitlyEnabled(string? audience, string? enabled)
    {
        await using var host = Build(new Dictionary<string, string?>
        {
            ["Scfd:Sources:Audience"] = audience,
            [AiEnabledSetting] = enabled,
        });
        await using var scope = host.Services.CreateAsyncScope();

        scope.ServiceProvider.GetService<IAiRunner>().Should().BeNull();

        var run = await RunAsync(host.Services, ["prompt", "--file", "-", "--by", "fixture"]);

        run.Exit.Should().Be(1);
        run.Output.Should().BeEmpty();
        run.Error.Should().Contain(AiEnabledSetting);
    }

    [Fact]
    public async Task Host_ShouldUseTheHarvestDatabaseAndOnlyRoutesWithConfiguredProviders()
    {
        await using var host = Build(new Dictionary<string, string?>
        {
            [AiEnabledSetting] = "true",
            ["DB_CONNECTION"] = UnreachableDatabase,
            ["Ai:Module:ConnectionString"] = "Host=wrong;Database=unrelated",
            ["Ai:Module:RetriesPerModel"] = "0",
            ["Ai:Providers:groq:Kind"] = "openai",
            ["Ai:Providers:groq:ApiKey"] = ProviderSecret,
            ["Ai:Providers:no-key:Kind"] = "openai",
            ["Ai:Providers:ollama:Kind"] = "ollama",
            [$"{RentalTermsOptions.SectionName}:Models:0"] = "Groq/openai/gpt-oss-20b",
            [$"{RentalTermsOptions.SectionName}:Models:1"] = "groq/openai/gpt-oss-20b",
            [$"{RentalTermsOptions.SectionName}:Models:2"] = "no-key/missing",
            [$"{RentalTermsOptions.SectionName}:Models:3"] = "unknown/missing",
            [$"{RentalTermsOptions.SectionName}:Models:4"] = "invalid",
            [$"{RentalTermsOptions.SectionName}:Models:5"] = "ollama/model",
        });
        await using var scope = host.Services.CreateAsyncScope();

        scope.ServiceProvider.GetRequiredService<IAiRunner>().Should().NotBeNull();
        var ai = host.Services.GetRequiredService<IOptions<AiModuleOptions>>().Value;
        ai.ConnectionString.Should().Be(UnreachableDatabase);
        ai.RetriesPerModel.Should().Be(0);
        host.Services.GetRequiredService<IOptions<RentalTermsOptions>>().Value.Models
            .Should().Equal("groq/openai/gpt-oss-20b", "ollama/model");
    }

    [Fact]
    public async Task Prompt_ShouldSaveFileAndStdinAsImmutableVersions_WhenTheHostIsLocal()
    {
        await using var database = await ContentSourcePostgres.NewDatabaseAsync();
        await using var host = Build(new Dictionary<string, string?>
        {
            [AiEnabledSetting] = "true",
            ["DB_CONNECTION"] = database,
        });
        await host.ConfigureAsync();
        var checks = await host.Services.GetRequiredService<HealthCheckService>().CheckHealthAsync();

        checks.Entries["database"].Status.Should().Be(HealthStatus.Healthy);
        checks.Entries["ai-database"].Status.Should().Be(HealthStatus.Healthy);

        string file = Path.GetTempFileName();
        (int Exit, string Output, string Error) first;

        try
        {
            await File.WriteAllBytesAsync(file, Draft(PrivateTemplate));
            first = await RunAsync(host.Services, ["prompt", "--file", file, "--by", "file-operator"]);
        }
        finally
        {
            File.Delete(file);
        }

        using var input = new MemoryStream(Draft("Second synthetic prompt"));
        var second = await RunAsync(host.Services, ["prompt", "--by", "stdin-operator", "--file", "-"], input);

        VersionOf(first).Should().Be(1);
        VersionOf(second).Should().Be(2);
        first.Output.Should().NotContain(PrivateTemplate).And.NotContain("file-operator");
        first.Error.Should().BeEmpty();
        second.Error.Should().BeEmpty();

        await using var scope = host.Services.CreateAsyncScope();
        var prompts = scope.ServiceProvider.GetRequiredService<IPromptsBroker>();
        var useCase = (await prompts.GetUseCaseAsync(RentalTermsDefinition.UseCase)).ValueOrThrow();

        useCase.PromptMode.Should().Be(PromptMode.Versioned);
        useCase.KeepOutputs.Should().BeFalse();
        useCase.Route.Should().BeEmpty();
        using var actualSchema = JsonDocument.Parse(useCase.OutputSchema!);
        using var expectedSchema = JsonDocument.Parse(RentalTermsDefinition.OutputSchema);
        JsonElement.DeepEquals(actualSchema.RootElement, expectedSchema.RootElement).Should().BeTrue();

        var promptsSaved = (await prompts.ListPromptsAsync(RentalTermsDefinition.UseCase)).ValueOrThrow();

        promptsSaved.Select(prompt => prompt.Version).Should().Equal(2, 1);
        promptsSaved.Select(prompt => prompt.CreatedBy).Should().Equal("stdin-operator", "file-operator");
        promptsSaved[1].SystemTemplate.Should().Be(PrivateTemplate);
        promptsSaved[1].Parameters.Should().Be(new PromptParameters
        {
            MaxOutputTokens = 512, Temperature = 0.2, Effort = "low",
        });
    }

    [Fact]
    public async Task Prompt_ShouldRefuseWithoutReplacing_WhenTheUseCaseIsInRewriteMode()
    {
        await using var database = await ContentSourcePostgres.NewDatabaseAsync();
        await using var host = Build(new Dictionary<string, string?>
        {
            [AiEnabledSetting] = "true",
            ["DB_CONNECTION"] = database,
        });
        await host.ConfigureAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var prompts = scope.ServiceProvider.GetRequiredService<IPromptsBroker>();
        (await prompts.PutUseCaseAsync(new()
        {
            Key = RentalTermsDefinition.UseCase,
            PromptMode = PromptMode.Rewrite,
            OutputSchema = RentalTermsDefinition.OutputSchema,
            KeepOutputs = false,
        })).ValueOrThrow();
        using var input = new MemoryStream(Draft(PrivateTemplate));

        var run = await RunAsync(host.Services, ["prompt", "--file", "-", "--by", "fixture"], input);

        run.Exit.Should().Be(1);
        run.Output.Should().BeEmpty();
        run.Error.Should().Contain("versioned").And.NotContain(PrivateTemplate);
        (await prompts.GetUseCaseAsync(RentalTermsDefinition.UseCase)).ValueOrThrow()
            .PromptMode.Should().Be(PromptMode.Rewrite);
        (await prompts.ListPromptsAsync(RentalTermsDefinition.UseCase)).ValueOrThrow().Should().BeEmpty();
    }

    [Fact]
    public async Task Prompt_ShouldNeverEchoPrivateText_WhenArgumentsOrDraftsAreInvalid()
    {
        await using var host = Build(new Dictionary<string, string?> { [AiEnabledSetting] = "true" });
        var usage = await RunAsync(host.Services, ["prompt", "--file", "-"]);

        usage.Exit.Should().Be(2);
        usage.Output.Should().BeEmpty();
        usage.Error.Should().Contain("Usage:");

        using var input = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(
            new { unexpectedPrivateField = PrivateTemplate }));
        var invalid = await RunAsync(host.Services, ["prompt", "--file", "-", "--by", "fixture"], input);

        invalid.Exit.Should().Be(1);
        invalid.Output.Should().BeEmpty();
        invalid.Error.Should().Contain("JSON prompt draft").And.NotContain(PrivateTemplate)
            .And.NotContain("unexpectedPrivateField");

        using var unbound = new MemoryStream(Draft(PrivateTemplate, "{{title}}"));
        var missing = await RunAsync(host.Services, ["prompt", "--file", "-", "--by", "fixture"], unbound);

        missing.Exit.Should().Be(1);
        missing.Output.Should().BeEmpty();
        missing.Error.Should().Contain("{{description}}").And.NotContain(PrivateTemplate);
    }

    private static byte[] Draft(string systemTemplate, string userTemplate = "{{ description }}")
    {
        return JsonSerializer.SerializeToUtf8Bytes(new PromptDraft
        {
            UseCase = RentalTermsDefinition.UseCase,
            SystemTemplate = systemTemplate,
            UserTemplate = userTemplate,
            By = "draft-author",
            Parameters = new() { MaxOutputTokens = 512, Temperature = 0.2, Effort = "low" },
        });
    }

    private static int VersionOf((int Exit, string Output, string Error) run)
    {
        run.Exit.Should().Be(0, run.Error);
        using var doc = JsonDocument.Parse(run.Output);
        doc.RootElement.EnumerateObject().Select(property => property.Name)
            .Should().BeEquivalentTo(new[] { "useCase", "version", "contentHash", "id" });
        doc.RootElement.GetProperty("useCase").GetString().Should().Be(RentalTermsDefinition.UseCase);
        doc.RootElement.GetProperty("contentHash").GetString().Should().HaveLength(12);
        return doc.RootElement.GetProperty("version").GetInt32();
    }

    private static WebApplication Build(Dictionary<string, string?> settings)
    {
        var builder = TestHostBuilder.Compose(new() { ["DB_CONNECTION"] = UnreachableDatabase }, settings);
        return builder.Build();
    }

    private static Task<(int Exit, string Output, string Error)> RunAsync(
        IServiceProvider services,
        string[] args,
        Stream? input = null)
    {
        return VerbOutput.CaptureAsync((output, error) => RentalTermsPromptVerb.RunAsync(services, args, input ?? Stream.Null, output, error, CancellationToken.None));
    }
}
