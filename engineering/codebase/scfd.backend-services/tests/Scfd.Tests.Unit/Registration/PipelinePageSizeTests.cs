using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace Scfd.Tests.Unit.Registration;

public sealed class PipelinePageSizeTests
{
    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    [InlineData(25)]
    [InlineData(1000)]
    public void ValidateLimits_ShouldAccept_WhenPageSizeIsAbsentOrInRange(int? pageSize)
    {
        RegistrationRules.ValidateLimits(new PipelineLimits { PageSize = pageSize }).Should().BeNull();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1001)]
    public void PageSizeRules_ShouldRejectAndKeepStoredLimits_WhenPageSizeIsOutOfRange(int pageSize)
    {
        var stored = new PipelineLimits { PageSize = 25, MaxPages = 3, MaxItems = 100 };
        (RegistrationRules.ValidateLimits(new PipelineLimits { PageSize = pageSize })?.Message)
            .Should().Be("PageSize must be 1–1000.");

        var update = RegistrationRules.MergeLimits(stored, new PipelineLimits { PageSize = pageSize });

        update.Error.Should().NotBeNull();
        update.Limits.Should().Be(stored);
    }

    [Fact]
    public void MergeLimits_ShouldKeepOtherLimitsAndOmittedValues_WhenOneLimitIsUpdated()
    {
        var stored = new PipelineLimits { PageSize = 25, MaxPages = 3, MaxItems = 100 };

        var update = RegistrationRules.MergeLimits(stored, new PipelineLimits { PageSize = 10 });

        update.Error.Should().BeNull();
        update.Limits.Should().Be(stored with { PageSize = 10 });
        var cadenceOnly = RegistrationRules.MergeLimits(update.Limits, new PipelineLimits { MaxPages = 2 });
        cadenceOnly.Error.Should().BeNull();
        cadenceOnly.Limits.Should().Be(stored with { PageSize = 10, MaxPages = 2 });
    }

    [Fact]
    public async Task FakeRegistry_ShouldPersistMergeAndRefusePageSize_WhenDeclaringAndUpdatingAPipeline()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var tenant = (await registry.RegisterTenantAsync(new() { Slug = "page-size", Name = "Page size" })).ValueOrThrow();
        var source = (await registry.DeclareContentSourceAsync(new()
        {
            Spec = ContentSourceSpecs.Web("example.test", ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await registry.PublisherKeyAsync("example.test") },
        })).ValueOrThrow();
        var declaration = new PipelineDeclaration
        {
            ContentSourceId = source.Id, Scope = new() { Url = "https://example.test/catalog" },
            Limits = new() { PageSize = 25, MaxPages = 3 },
        };
        (await registry.DeclarePipelineAsync(declaration with { Limits = new() { PageSize = 1001 } }))
            .Should().BeOfType<Result<PipelineModel>.Failure>();

        var pipeline = (await registry.DeclarePipelineAsync(declaration)).ValueOrThrow();
        var update = new PipelineUpdate { Scope = pipeline.Scope, Schedules = [], Limits = new() { PageSize = 10 } };
        (await registry.UpdatePipelineAsync(pipeline.Id, update)).ValueOrThrow().Limits.Should().Be(new PipelineLimits { PageSize = 10, MaxPages = 3 });
        (await registry.UpdatePipelineAsync(pipeline.Id, update with { Limits = new() { MaxPages = 2 } })).ValueOrThrow()
            .Limits.Should().Be(new PipelineLimits { PageSize = 10, MaxPages = 2 });
        (await registry.UpdatePipelineAsync(pipeline.Id, update with { Limits = new() { PageSize = 0 } }))
            .Should().BeOfType<Result<PipelineModel>.Failure>();
        (await registry.GetPipelineAsync(pipeline.Id)).ValueOrThrow().Limits.PageSize.Should().Be(10);
    }
}
