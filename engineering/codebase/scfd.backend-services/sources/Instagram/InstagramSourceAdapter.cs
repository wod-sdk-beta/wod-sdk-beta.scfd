using Microsoft.Extensions.Options;
using System.Text.Json;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;
using WoW.Two.Sdk.Beta.Be.SocialMedia.Instagram.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Enums;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Instagram;

/// <summary>Declares bounded recent-media collection for saved professional publisher profile URLs.</summary>
public sealed class InstagramSourceAdapter(IOptions<InstagramOptions>? options = null) : ISourceAdapter, IPostSourceConfigurationProvider, IPostSourcePipelineValidator, IPostSourceRunLimitsResolver
{
    /// <inheritdoc />
    public PostSourceConfigurationModel DescribeConfiguration(PostSourceModel source)
    {
        InstagramOptions settings = options?.Value ?? new();
        bool configured = CanServe(source) && InstagramConfiguration.IsValid(settings);
        string? postSourceProfile = InstagramPublishers.TryReadPostSourceProfile(InstagramPublishers.HandleOf(source.Url), out _, out string profile) ? profile : null;
        return new()
        {
            DisplayName = "Instagram professional publishers",
            ReadinessType = configured ? PostSourceReadinessType.Ready : PostSourceReadinessType.ConfigurationRequired,
            Message = configured ? "Local API configuration is present; publisher access is checked during execution."
                : "Configure the Meta token, professional account ID, API version and a request budget from 1 to 720 per hour.",
            ScopeSchema = JsonSerializer.SerializeToElement(new
            {
                schema = PostSourceScopeSchemas.SchemaId, type = "object",
                properties = new { url = new { type = "string", format = "uri", title = "Publisher profile URL", @const = postSourceProfile,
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
    public Result ValidatePipeline(PostSourceModel source, PipelineScope scope, PipelineLimits limits)
    {
        if (!CanServe(source) || !InstagramPublishers.TryReadProfile(scope.Url, out _, out var profile)
            || !InstagramPublishers.IsPostSourceMatch(InstagramPublishers.HandleOf(source.Url), profile) || scope.IsRestrictedToPath || scope.Parameters.Count > 0)
            return Result.Fail(RegistrationErrors.Invalid("Instagram pipelines require the post source's public publisher profile URL, without query overrides or path restriction."));
        if (limits.PageSize is < 1 or > 50 || limits.MaxPages is < 1 or > PipelineConstants.MaxPagesCap)
            return Result.Fail(RegistrationErrors.Invalid("Instagram page size must be 1–50 and the run page limit 1–100."));
        if (limits.MaxItems is < 1 or > PipelineConstants.MaxItemsCap)
            return Result.Fail(RegistrationErrors.Invalid("Instagram posts per run must be 1–2000."));

        return Result.Ok();
    }

    /// <inheritdoc />
    public PipelineLimits ResolveRunLimits(PostSourceModel source, PipelineLimits limits, WorkType kind) =>
        kind is WorkType.Capture or WorkType.Sweep ? limits with
        {
            MaxItems = InstagramCollectionLimits.PostsPerRun(limits),
            PageSize = InstagramCollectionLimits.RequestSize, MaxPages = InstagramCollectionLimits.MaximumPages,
        } : limits;

    /// <summary>The stable private adapter key.</summary>
    public const string AdapterKey = "instagram-business-discovery";
    /// <inheritdoc />
    public string Key => AdapterKey;    /// <inheritdoc />
    public bool CanServe(PostSourceModel source) => source.Type == PostSourceType.Instagram
        && (InstagramPublishers.IsLegacyDomain(InstagramPublishers.HandleOf(source.Url)) || InstagramPublishers.TryReadPostSourceProfile(InstagramPublishers.HandleOf(source.Url), out _, out _));
    /// <inheritdoc />
    public AdapterDescriptor Describe(PostSourceModel source) => new()
    {
        SourceUrl = InstagramPublishers.TryReadPostSourceProfile(InstagramPublishers.HandleOf(source.Url), out _, out string profile) ? profile : null,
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
