using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Console;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Console;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Realtime;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Files.Client;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Search;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Identity.ApiKeys;
using WoD.Sdk.Beta.Be.Identity.Bff;
using WoD.Sdk.Beta.Be.Web.Json;
using WoD.Sdk.Beta.Be.Foundation.Options;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Errors;
using WoD.Sdk.Beta.Be.Web.ErrorTranslation;
using WoD.Sdk.Beta.Be.Web.ExceptionHandling;
using WoD.Sdk.Beta.Be.Web.Localization;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Configurations;

public static partial class HostConfiguration
{
    private const string ApiAuthenticationScheme = "HarvestApi";

    /// <summary>Holds the configuration key of the operator API key, set from a host file or the vault.</summary>
    public const string OperatorApiKeySetting = "Scfd:Operator:ApiKey";

    /// <summary>Holds the configuration section of the Files service.</summary>
    public const string FilesSettingsSection = "Scfd:Assets:Files";

    /// <summary>Holds the configuration key of how long one Files call of the startup sync may take.</summary>
    public const string FilesSyncTimeoutSetting = FilesSettingsSection + ":SyncTimeout";

    /// <summary>Hosts the Form 1 module on PostgreSQL, with its migration set and self-test.</summary>
    private static WebApplicationBuilder AddScfdModule(this WebApplicationBuilder builder)
    {
        builder.AddScfdStore();
        builder.Services.AddScfdFetching();
        builder.Services.AddValidatedSettings<SourceFetchOptions>(builder.Configuration, "Scfd:Fetch", options => options
            .Validate(value => value.Timeout > TimeSpan.Zero && value.MaximumResponseBytes > 0 && value.MaximumRedirects >= 0,
                "Scfd:Fetch requires a positive timeout and response limit, and a nonnegative redirect limit."));
        builder.Services.AddScfdReaders();
        builder.Services.AddScfdExtraction();
        builder.Services.AddScfdPosts();
        builder.Services.AddScfdDelivery();
        builder.Services.AddScfdSubscriptionPreview();
        builder.Services.AddScfdSubjectReads();
        builder.Services.AddScfdPostSearch();
        builder.Services.AddScfdContentSources();
        builder.Services.AddScfdEngine();
        builder.Services.AddValidatedSettings<ScfdEngineOptions>(builder.Configuration, "Scfd:Worker", options => options
            .Validate(value => value.LeaseDuration > TimeSpan.Zero && value.PollInterval > TimeSpan.Zero
                && value.MaxItems > 0 && value.MaxRequests > 0 && value.MaxBytes > 0 && value.MaxDuration > TimeSpan.Zero
                && value.RefusalBackoff > TimeSpan.Zero && value.AutoOffAfter is >= 0 and <= PipelineAutoOff.MaxAfter,
                "Scfd:Worker limits and intervals must be positive, and AutoOffAfter must be between 0 and 1000.")
            // A fetch that may wait longer than its step runs would be cancelled before its own deadline could name a wait.
            .Validate<IOptions<SourceFetchOptions>>((value, fetch) => fetch.Value.Timeout <= value.StepTimeout,
                "Scfd:Fetch:Timeout must not be longer than a step may run: Scfd:Worker:LeaseDuration less five seconds."));
        builder.Services.AddScfdWorker();
        return builder;
    }

    private static WebApplicationBuilder AddScfdStore(this WebApplicationBuilder builder)
    {
        // Resolve lazily so a test host's overrides reach the connection string and the key.
        builder.Services.AddScfd().Configure<IConfiguration>((options, configuration) =>
        {
            options.ConnectionString = ResolveConnectionString(configuration);
            options.OperatorApiKey = configuration[OperatorApiKeySetting];
            options.SyncFilesTimeout = configuration.GetValue(FilesSyncTimeoutSetting, options.SyncFilesTimeout);
        });

        // Declaring a publisher uploads its logo, so a Files service binds the client; a host with none is refused at boot.
        var files = builder.Configuration.GetSection(FilesSettingsSection);

        if (!string.IsNullOrWhiteSpace(files["BaseAddress"]))
            builder.Services.AddFilesClient(options => files.Bind(options))
                .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });

        return builder;
    }

    private static WebApplicationBuilder AddScfdAccess(this WebApplicationBuilder builder)
    {
        builder.Services.AddScfdApiKeys();
        builder.Services.AddApiKeyAuthentication(
            keys =>
            {
                keys.Marker = ApiKeyConstants.Marker;
                keys.RandomLength = ApiKeyConstants.RandomLength;
            },
            gate =>
            {
                // Key-only mode requires a key on protected /api calls, this machine included.
                gate.IsLocalAllowedWithoutKey = false;
                // The hub's negotiate and WebSocket requests need a live key like an /api call.
                gate.GuardedPaths.Add(ScfdHubServiceExtensions.HubPath);
                gate.OpenPaths.Add("/api/system/status");
                gate.OpenPaths.Add("/api/console/access");
            });
        builder.Services.AddValidatedSettings<ScfdServiceAccessOptions>(builder.Configuration,
            ScfdServiceAccessOptions.SectionName, rules => rules
                .Validate(options => !options.Enabled || options.HasValidIssuer() && !string.IsNullOrWhiteSpace(options.Audience),
                    "Scfd:ServiceAccess requires an HTTPS issuer and a resource audience.")
                .Validate(options => !options.Enabled || options.HasValidGrants(),
                    "Scfd:ServiceAccess:ClientGrantsJson must bind clients to valid tenant or operator scopes."));
        builder.Services.PostConfigure<ScfdServiceAccessOptions>(options => options.LoadGrants());
        builder.Services.AddAuthentication(options =>
        {
            options.DefaultScheme = ApiAuthenticationScheme;
            options.DefaultAuthenticateScheme = ApiAuthenticationScheme;
            options.DefaultChallengeScheme = ApiAuthenticationScheme;
            options.DefaultForbidScheme = ApiAuthenticationScheme;
        }).AddPolicyScheme(ApiAuthenticationScheme, null, options => options.ForwardDefaultSelector = context =>
        {
            var console = context.RequestServices.GetRequiredService<IOptions<ScfdConsoleOptions>>().Value;

            if (console.IsIdentityEnabled && !context.Request.Headers.ContainsKey("Authorization")
                && !context.Request.Headers.ContainsKey(ApiKeyAuthenticationDefaults.HeaderName))
                return BffAuthenticationSchemeConstants.Cookie;

            return context.RequestServices.GetRequiredService<IOptions<ScfdServiceAccessOptions>>().Value.Enabled
                ? ScfdServiceAccessOptions.Scheme : ApiKeyAuthenticationDefaults.Scheme;
        })
            .AddJwtBearer(ScfdServiceAccessOptions.Scheme, _ => { });
        builder.Services.AddOptions<JwtBearerOptions>(ScfdServiceAccessOptions.Scheme)
            .Configure<IOptions<ScfdServiceAccessOptions>>((options, access) =>
            {
                options.Authority = access.Value.Authority;
                options.Audience = access.Value.Audience;
                options.MapInboundClaims = false;
                options.SaveToken = false;
                options.IncludeErrorDetails = false;
                options.TokenValidationParameters.AuthenticationType = ScfdServiceAccessOptions.Scheme;
                options.TokenValidationParameters.ValidTypes = ["at+jwt", "application/at+jwt"];
                options.TokenValidationParameters.ClockSkew = TimeSpan.FromSeconds(30);
                options.TokenValidationParameters.IgnoreTrailingSlashWhenValidatingAudience = false;
            });
        builder.Services.AddAuthorization(options =>
        {
            options.AddPolicy(AccessPolicies.AnyCaller, policy => policy.AddAuthenticationSchemes(ApiAuthenticationScheme)
                .RequireAuthenticatedUser().AddRequirements(new ScfdAccessRequirement()));
            options.AddPolicy(AccessPolicies.Operator, policy => policy.AddAuthenticationSchemes(ApiAuthenticationScheme)
                .RequireAuthenticatedUser().AddRequirements(new ScfdAccessRequirement(IsOperatorRequired: true)));
            options.AddPolicy(AccessPolicies.TenantsRead, policy => policy.AddAuthenticationSchemes(ApiAuthenticationScheme)
                .RequireAuthenticatedUser().AddRequirements(new ScfdAccessRequirement(
                    ScfdScopeConstants.TenantsManage, IsIdentitySessionAllowed: true)));
            options.AddPolicy(AccessPolicies.ManageStorage, policy => policy.AddAuthenticationSchemes(ApiAuthenticationScheme)
                .RequireAuthenticatedUser().AddRequirements(new ScfdAccessRequirement(IsOperatorRequired: true)));
            options.AddPolicy(AccessPolicies.ManageContentSources, policy => policy.AddAuthenticationSchemes(ApiAuthenticationScheme)
                .RequireAuthenticatedUser().AddRequirements(new ScfdAccessRequirement(
                    ScfdScopeConstants.ContentSourcesManage, IsOperatorRequired: true)));
            foreach (var scope in ScfdScopeConstants.All)
                options.AddPolicy(scope, policy => policy.AddAuthenticationSchemes(ApiAuthenticationScheme)
                    .RequireAuthenticatedUser().AddRequirements(new ScfdAccessRequirement(scope)));
        });
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<IAuthorizationHandler, ScfdAccessAuthorizationHandler>();
        builder.Services.AddScoped<CallerResolver>();
        builder.Services.AddScoped<WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.ContentSourceCapabilitiesResolver>();
        return builder;
    }

    /// <summary>Registers controllers on the SDK wire contract.</summary>
    private static WebApplicationBuilder AddControllers(this WebApplicationBuilder builder)
    {
        builder.Services.AddControllersWithSdkJson()
            .AddApplicationPart(typeof(HostConfiguration).Assembly);
        return builder;
    }

    /// <summary>Answers every refused request in one problem shape and in the caller's language.</summary>
    /// <remarks><c>Validation:Translation</c> of the host's configuration has the last word.</remarks>
    private static WebApplicationBuilder AddErrorAnswers(this WebApplicationBuilder builder)
    {
        builder.Services
            .AddFieldProblems()
            .AddSupportedLanguageTranslation()
            .AddValidatorTexts()
            .AddErrorTexts(typeof(HostConfiguration).Assembly)
            .AddLocalizableTexts()
            .AddReaderLanguage()
            .ConfigureValidation(options =>
            {
                options.Translation.Enabled = true;
                options.Translation.DefaultCulture = ScfdLanguageConstants.English;
                options.Translation.SupportedCultures.AddRange(ScfdLanguageConstants.All);
            });
        return builder;
    }

    /// <summary>Names the language of each API answer and tells caches it depends on the reader's.</summary>
    private static void UseApiReaderLanguage(this WebApplication app) =>
        app.UseWhen(static context => context.Request.Path.StartsWithSegments("/api"), static api => api.UseReaderLanguage());

    /// <summary>Resolves the connection string, <c>DB_CONNECTION</c> first.</summary>
    private static string ResolveConnectionString(IConfiguration configuration)
    {
        var connectionString = configuration["DB_CONNECTION"];
        if (string.IsNullOrWhiteSpace(connectionString))
            connectionString = configuration["DatabaseSettings:ConnectionString"];

        return connectionString ?? string.Empty;
    }
}
