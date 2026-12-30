using Microsoft.Extensions.Options;
using System.Text.Json;
using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Localization;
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
    private static readonly LocalizedText Name = ScfdLocalizedText.Of("Instagram professional publishers",
        ru: "Издатели с профессиональным аккаунтом Instagram",
        uz: "Instagramda professional akkauntli noshirlar");

    private static readonly LocalizedText Configured = ScfdLocalizedText.Of("Local API configuration is present; publisher access is checked during execution.",
        ru: "Настройки API заданы; доступ к издателю проверяется во время работы.",
        uz: "API sozlamalari kiritilgan; noshirga kirish ish paytida tekshiriladi.");

    private static readonly LocalizedText ConfigurationMissing = ScfdLocalizedText.Of("Configure the Meta token, professional account ID, API version and a request budget from 1 to 720 per hour.",
        ru: "Укажите токен Meta, идентификатор профессионального аккаунта, версию API и лимит от 1 до 720 запросов в час.",
        uz: "Meta tokeni, professional akkaunt identifikatori, API versiyasi va soatiga 1 dan 720 gacha so'rov limitini kiriting.");

    private static readonly LocalizedText ProfileTitle = ScfdLocalizedText.Of("Publisher profile URL",
        ru: "Адрес профиля издателя",
        uz: "Noshir profili manzili");

    private static readonly LocalizedText ProfileDescription = ScfdLocalizedText.Of("Save the public Instagram profile URL of an approved professional publisher.",
        ru: "Укажите адрес открытого профиля Instagram одобренного издателя с профессиональным аккаунтом.",
        uz: "Tasdiqlangan, professional akkauntli noshirning ochiq Instagram profili manzilini kiriting.");

    private static readonly LocalizedText PostsTitle = ScfdLocalizedText.Of("Posts per run",
        ru: "Публикаций за запуск",
        uz: "Bir ishga tushirishdagi postlar");

    private static readonly LocalizedText PostsDescription = ScfdLocalizedText.Of("Checks up to this many recent posts. Existing posts count.",
        ru: "Проверяет не больше указанного числа последних публикаций. Уже сохранённые тоже считаются.",
        uz: "So'nggi postlarning ko'pi bilan shuncha qismini tekshiradi. Saqlangan postlar ham hisobga olinadi.");

    /// <inheritdoc />
    public ContentSourceConfigurationModel DescribeConfiguration(ContentSourceModel source)
    {
        InstagramOptions settings = options?.Value ?? new();
        bool configured = CanServe(source) && InstagramConfiguration.IsValid(settings);
        string? contentSourceProfile = InstagramPublishers.TryReadContentSourceProfile(InstagramPublishers.HandleOf(source.Url), out _, out string profile) ? profile : null;
        return new()
        {
            DisplayName = Name,
            ReadinessType = configured ? ContentSourceReadinessType.Ready : ContentSourceReadinessType.ConfigurationRequired,
            Message = configured ? Configured
                : ConfigurationMissing,
            ScopeSchema = new LocalizedJson(culture => JsonSerializer.SerializeToElement(new
            {
                schema = ContentSourceScopeSchemas.SchemaId, type = "object",
                properties = new { url = new { type = "string", format = "uri", title = ProfileTitle.In(culture), @const = contentSourceProfile,
                    description = ProfileDescription.In(culture) } },
                required = new[] { "url" }, additionalProperties = false,
                limits = new
                {
                    maxItems = new
                    {
                        minimum = 1, maximum = PipelineConstants.MaxItemsCap, @default = InstagramCollectionLimits.DefaultPosts,
                        title = PostsTitle.In(culture), description = PostsDescription.In(culture),
                        legacyProduct = new[] { new { key = "pageSize", @default = 25 }, new { key = "maxPages", @default = 4 } },
                    },
                },
            })),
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
        WorkType kind) =>
        kind is WorkType.Capture or WorkType.Sweep ? limits with
        {
            MaxItems = InstagramCollectionLimits.PostsPerRun(limits),
            PageSize = InstagramCollectionLimits.RequestSize, MaxPages = InstagramCollectionLimits.MaximumPages,
        } : limits;

    /// <summary>Holds the adapter's stable key.</summary>
    public const string AdapterKey = "instagram-business-discovery";

    private const int MaxPageSize = 50;
    /// <inheritdoc />
    public string Key => AdapterKey;
    /// <inheritdoc />
    public bool CanServe(ContentSourceModel source) => source.PlatformInstanceType == PlatformInstanceType.Instagram
        && (InstagramPublishers.IsLegacyDomain(InstagramPublishers.HandleOf(source.Url)) || InstagramPublishers.TryReadContentSourceProfile(InstagramPublishers.HandleOf(source.Url), out _, out _));
    /// <inheritdoc />
    public AdapterDescriptor Describe(ContentSourceModel source) => new()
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
