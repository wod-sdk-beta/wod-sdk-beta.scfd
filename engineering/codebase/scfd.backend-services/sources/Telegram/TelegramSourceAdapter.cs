using System.Text.Json;
using WoD.Sdk.Beta.Be.Eca.SocialMedia.Telegram.Constants;
using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Localization;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Telegram;

/// <summary>Declares the bounded read of one public Telegram channel's web preview, one source per channel.</summary>
/// <remarks>Every channel source shares one host key, so all of them queue through one lane.</remarks>
public sealed class TelegramSourceAdapter : ISourceAdapter, IContentSourceConfigurationProvider, IContentSourcePipelineValidator, IContentSourceRunLimitsResolver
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
    public bool CanServe(ContentSourceModel source) => source.PlatformInstanceType == PlatformInstanceType.Telegram && TelegramChannels.TryReadSource(source.Url, out _);

    /// <inheritdoc />
    public AdapterDescriptor Describe(ContentSourceModel source) => new()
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

    private static readonly LocalizedText Name = ScfdLocalizedText.Of("Telegram channel preview",
        ru: "Открытая страница канала Telegram",
        uz: "Telegram kanalining ochiq sahifasi");

    private static readonly LocalizedText Message = ScfdLocalizedText.Of($"Reads the channel's public web preview with no account, bot or proxy. Each post links to its {TelegramConstants.Host} permalink; access is checked on each run.",
        ru: $"Читает открытую веб-страницу канала без аккаунта, бота и прокси. У каждой публикации есть постоянная ссылка {TelegramConstants.Host}; доступ проверяется при каждом запуске.",
        uz: $"Kanalning ochiq veb-sahifasini akkaunt, bot va proksisiz o'qiydi. Har bir postning doimiy {TelegramConstants.Host} havolasi bor; kirish har bir ishga tushirishda tekshiriladi.");

    private static readonly LocalizedText PreviewTitle = ScfdLocalizedText.Of("Channel preview URL",
        ru: "Адрес открытой страницы канала",
        uz: "Kanalning ochiq sahifasi manzili");

    private static readonly LocalizedText PreviewDescription = ScfdLocalizedText.Of($"Save the public preview page of the channel, https://{TelegramConstants.Host}/s/{{username}}.",
        ru: $"Укажите открытую страницу канала: https://{TelegramConstants.Host}/s/{{username}}.",
        uz: $"Kanalning ochiq sahifasini kiriting: https://{TelegramConstants.Host}/s/{{username}}.");

    private static readonly LocalizedText PagesTitle = ScfdLocalizedText.Of("Pages per run",
        ru: "Страниц за запуск",
        uz: "Bir ishga tushirishdagi sahifalar");

    private static readonly LocalizedText PagesDescription = ScfdLocalizedText.Of("Reads the newest page, then earlier pages, up to this many.",
        ru: "Читает самую новую страницу, затем более ранние, не больше указанного числа.",
        uz: "Avval eng yangi sahifani, keyin oldingilarini o'qiydi, ko'pi bilan shuncha.");

    /// <inheritdoc />
    public ContentSourceConfigurationModel DescribeConfiguration(ContentSourceModel source) => new()
    {
        DisplayName = Name,
        Message = Message,
        ScopeSchema = new(culture => JsonSerializer.SerializeToElement(new
        {
            schema = ContentSourceScopeSchemas.SchemaId, type = "object",
            properties = new
            {
                url = new
                {
                    type = "string", format = "uri", title = PreviewTitle.In(culture),
                    @const = TelegramChannels.TryReadSource(source.Url, out string username) ? TelegramChannels.PreviewUrl(username) : null,
                    description = PreviewDescription.In(culture),
                },
            },
            required = new[] { "url" }, additionalProperties = false,
            limits = new
            {
                maxPages = new
                {
                    minimum = 1, maximum = MaxPagesPerRun, @default = MaxPagesPerRun, title = PagesTitle.In(culture),
                    description = PagesDescription.In(culture),
                },
            },
        })),
        PostView = new() { ShouldShowSourceText = true },
    };

    /// <inheritdoc />
    public Result ValidatePipeline(
        ContentSourceModel source,
        PipelineScope scope,
        PipelineLimits limits)
    {
        if (!TelegramChannels.TryReadSource(source.Url, out string username)
            || scope.Parameters.Count > 0 || scope.IsRestrictedToPath
            || scope.Url is not null && !(TelegramChannels.TryReadSeed(scope.Url, out string scoped) && scoped == username))
            return Result.Fail(TelegramPipelineErrorTexts.ScopeUnsupported.ToFieldError(
                scope.Parameters.Count > 0 ? "Scope.Parameters" : scope.IsRestrictedToPath ? "Scope.IsRestrictedToPath" : "Scope.Url",
                [("url", $"https://{TelegramConstants.Host}/s/{{username}}")]));
        if (limits.MaxPages is < 1 or > MaxPagesPerRun)
            return Result.Fail(TelegramPipelineErrorTexts.PagesOutOfRange.ToFieldError("Limits.MaxPages", [("max", MaxPagesPerRun)]));
        if (limits.MaxItems is < 1 or > PipelineConstants.MaxItemsCap)
            return Result.Fail(TelegramPipelineErrorTexts.ItemsOutOfRange.ToFieldError("Limits.MaxItems", [("max", PipelineConstants.MaxItemsCap)]));

        return Result.Ok();
    }

    /// <inheritdoc />
    public PipelineLimits ResolveRunLimits(
        ContentSourceModel source,
        PipelineLimits limits,
        WorkType kind) =>
        kind is WorkType.Capture or WorkType.Sweep
            ? limits with { MaxPages = Math.Min(limits.MaxPages ?? MaxPagesPerRun, MaxPagesPerRun) }
            : limits;
}
