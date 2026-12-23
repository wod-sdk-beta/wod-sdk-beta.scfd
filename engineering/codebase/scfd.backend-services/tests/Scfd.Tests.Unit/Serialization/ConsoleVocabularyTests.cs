using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using AwesomeAssertions.Execution;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Identity.ApiKeys;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps.Enums;
using WoD.Sdk.Beta.Be.Scfd.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Web.Json;

namespace Scfd.Tests.Unit.Serialization;

/// <summary>Every <c>as const</c> vocabulary of the console's contracts holds what the API writes and serves.</summary>
public sealed partial class ConsoleVocabularyTests
{
    private static readonly JsonSerializerOptions Wire = ApiWire();

    private static readonly IReadOnlyDictionary<string, Type> Enums = EnumsByName();

    /// <summary>Holds the vocabularies whose C# source is not the enum of the same name.</summary>
    private static readonly IReadOnlyDictionary<string, Func<IEnumerable<string>>> Named = new Dictionary<string, Func<IEnumerable<string>>>
    {
        ["AccessType"] = Of<EventAccessType>,
        ["AttentionKind"] = Of<ContentSourceAttentionType>,
        ["AttentionSeverity"] = Of<ContentSourceAttentionSeverityLevel>,
        ["BuildYearRole"] = Of<ListingBuildYearRoleType>,
        ["CallErrorKind"] = () => Of(Enums["AiErrorKind"]),
        ["CallOutcome"] = () => Of(Enums["AiOutcome"]),
        ["CatalogContentSourceKind"] = Of<CatalogType>,
        ["CatalogContentSourceState"] = Of<CatalogStatus>,
        // A date is stated or estimated; a rental term is present, absent or in conflict.
        ["Certainty"] = () => Of<DateCertaintyType>().Concat(Of<RentalTermStatus>().Except(Of(RentalTermStatus.Unknown))),
        ["CommercialType"] = Of<ListingCommercialType>,
        ["ContentSourceOverviewState"] = Of<ContentSourceCollectionStatus>,
        ["ContentSourcePostFilterKey"] = () => ContentSourcePostFilterKeys.All,
        ["ExtractionUseCaseType"] = () => Written<ProcessedExtractionModel>("UseCaseType"),
        ["HostChallengeKind"] = () => Written<HostHealthModel>("LastChallengeType"),
        ["LinkCheckOutcome"] = () => Written<PostLinkModel>("LastCheckOutcomeType"),
        ["LinkCheckRunKind"] = () => Written<PostLinkModel>("LastCheckRunType"),
        ["MentionKind"] = Of<LocationType>,
        ["OfferType"] = Of<ListingOfferType>,
        ["OperationResultStatus"] = Of<StepOperationStatus>,
        ["PipelineStageKind"] = () => PipelineStageKinds.All.SelectMany(kind => Of(kind)),
        ["PriceBasis"] = Of<ListingPriceBasisType>,
        ["ProcessedSubjectType"] = Of<PostSubjectType>,
        ["ProcessingPassType"] = () => Written<ProcessedPassModel>("PassType"),
        ["PropertyType"] = Of<ListingPropertyType>,
        ["SpaceUse"] = Of<ListingSpaceUseType>,
        ["StageMode"] = Of<ContentSourceStageModeType>,
        ["SubscriptionMode"] = Of<DeliveryModeType>,
    };

    /// <summary>Holds the vocabularies and members no C# type declares, each with the reason.</summary>
    private static readonly IReadOnlyDictionary<string, string> ConsoleOnly = new Dictionary<string, string>
    {
        ["AttentionKind.WorkerOff"] = "The console adds this row from the worker switch; the summary sends no such attention.",
        ["CaptureFlag"] = "The server writes these flags as text; ConsoleContractPagesTests records the ones a post carries.",
    };

    /// <summary>Holds the constant groups, each member mapped to the server's value for it.</summary>
    private static readonly IReadOnlyDictionary<string, Func<string, string?>> Constants = new Dictionary<string, Func<string, string?>>
    {
        ["ApiKeyConstants"] = member => member == "headerName"
            ? ApiKeyAuthenticationDefaults.HeaderName
            : Constant(typeof(ApiKeyConstants), member),
        ["ContentSourceProcessedLimits"] = member => Constant(typeof(ContentSourceProcessedQuery), member + "Limit"),
        ["ContentSourceRunLimits"] = member => Constant(typeof(ContentSourceRunQuery), member + "PageSize"),
        ["RegistrationRouteConstants"] = member => member switch
        {
            "tenants" or "tenantApiKeys" or "apiKeys" or "contentSources" or "pipelines" or "tenantIdParameter"
                => Constant(typeof(RegistrationRouteConstants), member),
            "contentSourceOverview" => ContentSourceRouteConstants.Overview,
            "contentSourceCatalog" => ContentSourceRouteConstants.Catalog,
            "contentPublishers" => ContentSourceRouteConstants.ContentPublishers,
            "posts" => PostRouteConstants.Posts,
            // The server declares these paths on its controllers only.
            _ => null,
        },
        ["ScfdScopeConstants"] = member => Constant(typeof(ScfdScopeConstants), member),
        ["SubjectRouteConstants"] = member => Constant(typeof(SubjectRouteConstants), member),
    };

    [Fact]
    public void Vocabularies_ShouldHoldTheValuesTheApiWrites()
    {
        var console = Read();

        var unknown = new List<string>();
        using var scope = new AssertionScope();
        foreach (var (name, members) in console.Where(entry => !Constants.ContainsKey(entry.Key) && !ConsoleOnly.ContainsKey(entry.Key)))
        {
            var server = Named.TryGetValue(name, out var named) ? named() : Enums.TryGetValue(name, out var type) ? Of(type) : null;
            var mirrored = members.Where(member => !ConsoleOnly.ContainsKey($"{name}.{member.Key}")).Select(member => member.Value);
            if (server is null) unknown.Add(name);
            else mirrored.Should().BeEquivalentTo(server.Distinct(), $"the console's {name} mirrors the API");
        }

        unknown.Should().BeEmpty("a vocabulary with no C# enum of its name needs its source named in this test");

        var declared = console.Keys.Concat(console.SelectMany(entry => entry.Value.Keys.Select(member => $"{entry.Key}.{member}")));
        Named.Keys.Concat(ConsoleOnly.Keys).Concat(Constants.Keys).Except(declared)
            .Should().BeEmpty("this test names only what the console declares");
    }

    [Fact]
    public void Constants_ShouldMatchTheServers()
    {
        var console = Read();
        var routes = ServedRoutes();

        using var scope = new AssertionScope();
        foreach (var (name, server) in Constants)
        {
            foreach (var (member, value) in console[name])
            {
                if (name == "RegistrationRouteConstants" && value.StartsWith('/'))
                {
                    routes.Should().Contain(
                        route => route == value || route.StartsWith(value + "/{", StringComparison.Ordinal),
                        $"the API serves {name}.{member} or a resource beneath it");
                    if (server(member) is { } declared) value.Should().Be("/" + declared.TrimStart('/'), $"{name}.{member}");
                }
                else
                {
                    value.Should().Be(server(member), $"{name}.{member} mirrors the API");
                }
            }
        }

        console["ScfdScopeConstants"].Values.Should().BeEquivalentTo(ScfdScopeConstants.All, "the console knows every scope");
    }

    private static Dictionary<string, Dictionary<string, string>> Read()
    {
        var found = new Dictionary<string, Dictionary<string, string>>();
        foreach (var file in Directory.EnumerateFiles(ContractsFolder(), "*.ts"))
        {
            var source = Comment().Replace(File.ReadAllText(file), "");
            var vocabularies = Vocabulary().Matches(source);
            ObjectAsConst().Count(source).Should().Be(vocabularies.Count, $"every constant object of {Path.GetFileName(file)} is read");
            foreach (Match vocabulary in vocabularies)
            {
                var body = vocabulary.Groups[2].Value;
                Member().Replace(body, "").Trim().Should().BeEmpty($"every member of {vocabulary.Groups[1].Value} is read");
                found.Add(vocabulary.Groups[1].Value, Member().Matches(body).ToDictionary(
                    member => member.Groups[1].Value,
                    member => member.Groups[2].Success ? member.Groups[2].Value : member.Groups[3].Value));
            }
        }

        return found;
    }

    private static string ContractsFolder()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Scfd.BackendServices.slnx")))
                return Path.GetFullPath(Path.Combine(folder.FullName, "../scfd.frontend-services/packages/fe-scfd/src/contracts"));
        }

        throw new DirectoryNotFoundException("No Scfd.BackendServices.slnx above the test output.");
    }

    private static JsonSerializerOptions ApiWire()
    {
        var services = new ServiceCollection();
        services.AddControllersWithSdkJson();
        using var provider = services.BuildServiceProvider();
        var wire = provider.GetRequiredService<IOptions<JsonOptions>>().Value.JsonSerializerOptions;
        wire.MakeReadOnly(populateMissingResolver: true);
        return wire;
    }

    private static IEnumerable<string> Of<TEnum>() where TEnum : struct, Enum => Of(typeof(TEnum));

    private static IEnumerable<string> Of(Type type) => Enum.GetValues(type).Cast<object>().Select(value => Text(value, type));

    private static IEnumerable<string> Of<TEnum>(TEnum value) where TEnum : struct, Enum => [Text(value, typeof(TEnum))];

    private static string Text(object value, Type type) => JsonSerializer.SerializeToElement(value, type, Wire).GetString()!;

    /// <summary>Reads each value of an enum property as its model writes it, so a converter on the property counts.</summary>
    private static IEnumerable<string> Written<TModel>(string property) where TModel : class
    {
        var info = typeof(TModel).GetProperty(property)!;
        foreach (var value in Enum.GetValues(Nullable.GetUnderlyingType(info.PropertyType) ?? info.PropertyType))
        {
            var model = RuntimeHelpers.GetUninitializedObject(typeof(TModel));
            info.SetValue(model, value);
            yield return JsonSerializer.SerializeToElement(model, typeof(TModel), Wire)
                .GetProperty(JsonNamingPolicy.CamelCase.ConvertName(property)).GetString()!;
        }
    }

    private static Dictionary<string, Type> EnumsByName()
    {
        var own = typeof(ConsoleVocabularyTests).Assembly.GetReferencedAssemblies()
            .Where(name => name.Name!.StartsWith("WoD.Sdk.Beta.Be", StringComparison.Ordinal) || name.Name == "Scfd.Api")
            .Select(Assembly.Load);
        return own.SelectMany(assembly => assembly.GetTypes()).Where(type => type.IsEnum && !type.IsNested)
            .GroupBy(type => type.Name).Where(named => named.Count() == 1).ToDictionary(named => named.Key, named => named.Single());
    }

    private static string? Constant(Type type, string member) => Convert.ToString(
        type.GetField(char.ToUpperInvariant(member[0]) + member[1..], BindingFlags.Public | BindingFlags.Static)?.GetRawConstantValue(),
        CultureInfo.InvariantCulture);

    /// <summary>Lists the path of every controller action, with its leading slash.</summary>
    private static HashSet<string> ServedRoutes()
    {
        var controllers = new[] { typeof(WoD.Sdk.Beta.Be.Scfd.Hosting.Registration.Access.ScfdServiceAccessOptions).Assembly, typeof(Program).Assembly }
            .SelectMany(assembly => assembly.GetTypes()).Where(type => type.IsSubclassOf(typeof(ControllerBase)));
        return [.. controllers.SelectMany(controller =>
        {
            var prefix = controller.GetCustomAttribute<RouteAttribute>()?.Template ?? "";
            return controller.GetMethods().SelectMany(action => action.GetCustomAttributes<HttpMethodAttribute>())
                .Select(verb => verb.Template is not { } template ? prefix
                    : template.StartsWith('/') ? template.TrimStart('/')
                    : $"{prefix}/{template}")
                .Select(path => "/" + path);
        })];
    }

    [GeneratedRegex(@"/\*.*?\*/|^\s*//[^\n]*", RegexOptions.Singleline | RegexOptions.Multiline)]
    private static partial Regex Comment();

    [GeneratedRegex(@"export const (\w+)(?::[^=]+)? = \{(.*?)\}\s*as const;", RegexOptions.Singleline)]
    private static partial Regex Vocabulary();

    [GeneratedRegex(@"\}\s*as const")]
    private static partial Regex ObjectAsConst();

    [GeneratedRegex(@"(\w+)\s*:\s*(?:'([^']*)'|(\d+))\s*,?")]
    private static partial Regex Member();
}
