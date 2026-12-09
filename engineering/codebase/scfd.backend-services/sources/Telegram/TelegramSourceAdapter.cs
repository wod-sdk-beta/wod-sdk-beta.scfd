using System.Text.Json;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;
using WoW.Two.Sdk.Beta.Be.SocialMedia.Telegram.Constants;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Telegram;

/// <summary>Declares the bounded read of one public Telegram channel's web preview, one source per channel.</summary>
/// <remarks>Every channel source shares the host key <see cref="TelegramConstants.Host"/>, so the engine paces all of them
/// through one lane, <see cref="RequestGap"/> apart. A run reads the newest page and at most
/// <see cref="MaxPagesPerRun"/> pages in all.</remarks>
public sealed class TelegramSourceAdapter : ISourceAdapter, IPostSourceConfigurationProvider, IPostSourcePipelineValidator, IPostSourceRunLimitsResolver
{
    /// <summary>The stable private reader key.</summary>
    public const string AdapterKey = "telegram-preview";

    /// <summary>Holds the maximum number of preview pages per run.</summary>
    public const int MaxPagesPerRun = 3;

    /// <summary>Holds the minimum interval between preview host requests.</summary>
    public static readonly TimeSpan RequestGap = TimeSpan.FromSeconds(10);

    /// <inheritdoc />
    public string Key => AdapterKey;

    /// <inheritdoc />
    public bool CanServe(PostSourceModel source) => source.Type == PostSourceType.Telegram && TelegramChannels.TryReadSource(source.Url, out _);

    /// <inheritdoc />
    public AdapterDescriptor Describe(PostSourceModel source) => new()
    {
        SourceUrl = TelegramChannels.TryReadSource(source.Url, out string username) ? TelegramChannels.PreviewUrl(username) : null,
        HostKey = TelegramConstants.Host,
        Steps = [new() { Key = "enumerate", RoleType = StepRoleType.Enumerate, Requires = new() { MinDelay = RequestGap } }],
        Plans = new Dictionary<WorkType, IReadOnlyList<string>>
        {
            [WorkType.Capture] = ["enumerate"],
            [WorkType.Sweep] = ["enumerate"],
        },
    };

    /// <inheritdoc />
    public PostSourceConfigurationModel DescribeConfiguration(PostSourceModel source) => new()
    {
        DisplayName = "Telegram channel preview",
        Message = $"Reads the channel's public web preview with no account, bot or proxy. Each post links to its {TelegramConstants.Host} permalink; access is checked on each run.",
        ScopeSchema = JsonSerializer.SerializeToElement(new
        {
            schema = PostSourceScopeSchemas.SchemaId, type = "object",
            properties = new
            {
                url = new
                {
                    type = "string", format = "uri", title = "Channel preview URL",
                    @const = TelegramChannels.TryReadSource(source.Url, out string username) ? TelegramChannels.PreviewUrl(username) : null,
                    description = $"Save the public preview page of the channel, https://{TelegramConstants.Host}/s/{{username}}.",
                },
            },
            required = new[] { "url" }, additionalProperties = false,
            limits = new
            {
                maxPages = new
                {
                    minimum = 1, maximum = MaxPagesPerRun, @default = MaxPagesPerRun, title = "Pages per run",
                    description = "Reads the newest page, then earlier pages, up to this many.",
                },
            },
        }),
        PostView = new() { ShouldShowSourceText = true },
    };

    /// <inheritdoc />
    public Result ValidatePipeline(PostSourceModel source, PipelineScope scope, PipelineLimits limits)
    {
        if (!TelegramChannels.TryReadSource(source.Url, out string username)
            || scope.Parameters.Count > 0 || scope.IsRestrictedToPath
            || scope.Url is not null && !(TelegramChannels.TryReadSeed(scope.Url, out string scoped) && scoped == username))
            return Result.Fail(RegistrationErrors.Invalid(
                $"Telegram pipelines read the source's own channel preview, https://{TelegramConstants.Host}/s/{{username}}, without query overrides or path restriction."));
        if (limits.MaxPages is < 1 or > MaxPagesPerRun)
            return Result.Fail(RegistrationErrors.Invalid($"A Telegram preview run reads 1–{MaxPagesPerRun} pages."));
        if (limits.MaxItems is < 1 or > PipelineConstants.MaxItemsCap)
            return Result.Fail(RegistrationErrors.Invalid($"Telegram posts per run must be 1–{PipelineConstants.MaxItemsCap}."));

        return Result.Ok();
    }

    /// <inheritdoc />
    public PipelineLimits ResolveRunLimits(PostSourceModel source, PipelineLimits limits, WorkType kind) =>
        kind is WorkType.Capture or WorkType.Sweep
            ? limits with { MaxPages = Math.Min(limits.MaxPages ?? MaxPagesPerRun, MaxPagesPerRun) }
            : limits;
}
