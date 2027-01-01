using Microsoft.Extensions.Options;
using System.Text.Json;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Eca.SocialMedia.Instagram.Constants;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;

/// <summary>Declares bounded recent-media collection for saved professional publisher profile URLs.</summary>
public sealed class InstagramSourceAdapter(IOptions<InstagramOptions>? options = null) : ISourceAdapter, IContentSourceConfigurationProvider, IContentSourcePipelineValidator, IContentSourceRunLimitsResolver
{
    /// <inheritdoc />
    public ContentSourceConfigurationModel DescribeConfiguration(ContentSourceModel source)
    {
        InstagramOptions settings = options?.Value ?? new();
        bool configured = CanServe(source) && InstagramConfiguration.IsValid(settings);
        string? contentSourceProfile = InstagramPublishers.TryReadContentSourceProfile(InstagramPublishers.HandleOf(source.Url), out _, out string profile) ? profile : null;
        return new()
        {
            DisplayName = "Instagram professional publishers",
            ReadinessType = configured ? ContentSourceReadinessType.Ready : ContentSourceReadinessType.ConfigurationRequired,
            Message = configured ? "Local API configuration is present; publisher access is checked during execution."
                : "Configure the Meta token, professional account ID, API version and a request budget from 1 to 720 per hour.",
            ScopeSchema = JsonSerializer.SerializeToElement(new
            {
                schema = ContentSourceScopeSchemas.SchemaId, type = "object",
                properties = new { url = new { type = "string", format = "uri", title = "Publisher profile URL", @const = contentSourceProfile,
                    description = "Save the public Instagram profile URL of an approved professional publisher." } },
                required = new[] { "url" }, additionalProperties = false,
                limits = new
                {
                    maxItems = new
                    {
                        minimum = 1, maximum = PipelineConstants.MaxItemsCap, @default = InstagramCollectionLimits.DefaultPosts,
                        title = "Posts per run", description = "Checks up to this many recent posts. Existing posts count.",
                        legacyProduct = new[] { new { key = "pageSize", @default = 25 }, new { key = "maxPages", @default = 4 } },
                    },
                },
            }),
        };
    }

    /// <inheritdoc />
    public Result ValidatePipeline(
        ContentSourceModel source,
        PipelineScope scope,
        PipelineLimits limits)
    {
        if (!CanServe(source) || !InstagramPublishers.TryReadProfile(scope.Url, out _, out var profile)
            || !InstagramPublishers.IsContentSourceMatch(InstagramPublishers.HandleOf(source.Url), profile) || scope.IsRestrictedToPath || scope.Parameters.Count > 0)
            return Result.Fail(InstagramPipelineErrorTexts.ScopeUnsupported.ToFieldError(
                scope.Parameters.Count > 0 ? "Scope.Parameters" : scope.IsRestrictedToPath ? "Scope.IsRestrictedToPath" : "Scope.Url"));
        if (limits.PageSize is < 1 or > MaxPageSize)
            return Result.Fail(InstagramPipelineErrorTexts.PageSizeOutOfRange.ToFieldError("Limits.PageSize", [("max", MaxPageSize)]));
        if (limits.MaxPages is < 1 or > PipelineConstants.MaxPagesCap)
            return Result.Fail(InstagramPipelineErrorTexts.PagesOutOfRange.ToFieldError("Limits.MaxPages", [("max", PipelineConstants.MaxPagesCap)]));
        if (limits.MaxItems is < 1 or > PipelineConstants.MaxItemsCap)
            return Result.Fail(InstagramPipelineErrorTexts.ItemsOutOfRange.ToFieldError("Limits.MaxItems", [("max", PipelineConstants.MaxItemsCap)]));

        return Result.Ok();
    }

    /// <inheritdoc />
    public PipelineLimits ResolveRunLimits(
        ContentSourceModel source,
        PipelineLimits limits,
        WorkType kind)
    {
        return kind is WorkType.Capture or WorkType.Sweep ? limits with
        {
            MaxItems = InstagramCollectionLimits.PostsPerRun(limits),
            PageSize = InstagramCollectionLimits.RequestSize, MaxPages = InstagramCollectionLimits.MaximumPages,
        } : limits;
    }

    /// <summary>Holds the adapter's stable key.</summary>
    public const string AdapterKey = "instagram-business-discovery";

    private const int MaxPageSize = 50;
    /// <inheritdoc />
    public string Key => AdapterKey;

    /// <inheritdoc />
    public bool CanServe(ContentSourceModel source)
    {
        return source.PlatformInstanceType == PlatformInstanceType.Instagram
            && (InstagramPublishers.IsLegacyDomain(InstagramPublishers.HandleOf(source.Url)) || InstagramPublishers.TryReadContentSourceProfile(InstagramPublishers.HandleOf(source.Url), out _, out _));
    }

    /// <inheritdoc />
    public AdapterDescriptor Describe(ContentSourceModel source)
    {
        return new()
        {
            SourceUrl = InstagramPublishers.TryReadContentSourceProfile(InstagramPublishers.HandleOf(source.Url), out _, out string profile) ? profile : null,
            HostKey = InstagramPublishers.IsLegacyDomain(InstagramPublishers.HandleOf(source.Url)) ? null : InstagramConstants.Host,
            Steps = [new()
            {
                Key = "enumerate", RoleType = StepRoleType.Enumerate,
                Requires = new() { ShouldQueueAtHostPace = true },
            }],
            Plans = new Dictionary<WorkType, IReadOnlyList<string>>
            {
                [WorkType.Capture] = ["enumerate"], [WorkType.Sweep] = ["enumerate"],
            },
        };
    }
}
