using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Api.Configurations;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Errors;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Testing.Texts;

namespace ScfdAdapters.Tests.Unit.Declarations;

/// <summary>Every text a registered package, reader or processor declares for people, in every language.</summary>
public sealed class PackageTextTests
{
    private static readonly string[] TextMembers = ["label", "title", "description"];

    /// <summary>Holds one address per reader.</summary>
    private static readonly string[] Addresses =
    [
        "https://www.afisha.uz/", "https://anons.uz/", "https://birbir.uz/", "https://caexuzbekistan.com/", "https://craftfair.uz/",
        "https://domtut.uz/", "https://tashkent.etagi.com/", "https://hata.uz/", "https://immo.uz/", "https://www.instagram.com/afishauz/",
        "https://api.joymee.uz/", "https://www.olx.uz/", "https://realt24.uz/", "https://realting.uz/", "https://ikkilamchi.salomuy.uz/",
        "https://t.me/afishauz", "https://api.uybor.uz/", "https://uzexpocentre.uz/",
    ];

    private static readonly WebApplicationBuilder Host = ComposedHost();

    [Fact]
    public void Brands_ShouldBeDescribedInEveryLanguage_WhenTheHostRegistersTheirPackage()
    {
        using var services = Host.Services.BuildServiceProvider();
        var packages = services.GetServices<ContentPackageDeclaration>().ToArray();

        packages.Should().NotBeEmpty();
        TextChecks.Languages(packages.SelectMany(package => package.Brands).Select(brand => brand.Description), ScfdLanguageConstants.Translated)
            .Should().BeEmpty();
        packages.Should().OnlyContain(package => package.ContentPublishers.All(publisher =>
            package.Brands.Any(brand => brand.OrganizationKey == publisher.Key && brand.Description.Text == publisher.Description)),
            "a publisher that shows another text than its brand has no translation");
    }

    [Fact]
    public void Readers_ShouldDeclareTheirTextsInEveryLanguage_WhenTheyDescribeTheirSource()
    {
        var described = Described();

        described.Should().HaveCount(Addresses.Length);
        TextChecks.Languages(described.SelectMany(item => TextsOf(item.Configuration)), ScfdLanguageConstants.Translated).Should().BeEmpty();
        // A brand's name is no text; one that describes the reader has every language.
        TextChecks.Languages(described.Select(item => item.Configuration.DisplayName).Where(name => name.Translations.Count > 0),
            ScfdLanguageConstants.Translated).Should().BeEmpty();
    }

    [Fact]
    public void Schemas_ShouldDifferByLanguageInTheirTextsOnly_WhenAReaderDeclaresThem()
    {
        foreach (var (reader, configuration) in Described())
        foreach (var schema in new[] { configuration.ScopeSchema, configuration.SourceFieldsSchema }.OfType<LocalizedJson>())
        {
            var english = Texts(schema.In(null));
            foreach (var language in ScfdLanguageConstants.Translated)
            {
                var translated = Texts(schema.In(CultureInfo.GetCultureInfo(language)));

                translated.Skeleton.Should().Be(english.Skeleton, $"{reader} keeps its schema in '{language}'");
                translated.Values.Zip(english.Values).Where(pair => pair.First == pair.Second).Select(pair => pair.First)
                    .Should().BeEmpty($"{reader} writes every schema text in '{language}'");
            }
        }
    }

    [Fact]
    public void Processors_ShouldBeNamedInEveryLanguage_WhenTheHostRegistersThem()
    {
        using var services = Host.Services.BuildServiceProvider();
        var processors = services.GetKeyedServices<ICaptureProcessor>(KeyedService.AnyKey).ToArray();

        processors.Should().NotBeEmpty();
        TextChecks.Languages(processors.Select(processor => processor.Label), ScfdLanguageConstants.Translated).Should().BeEmpty();
    }

    private static IEnumerable<LocalizedText> TextsOf(ContentSourceConfigurationModel configuration) =>
    [
        .. configuration.Message is { } message ? [message] : Array.Empty<LocalizedText>(),
        .. configuration.PostFilters.SelectMany(filter => filter.Options.Select(option => option.Label).Prepend(filter.Label)),
    ];

    /// <summary>Lists every reader of the source packages, bound or not, and what it says about its source.</summary>
    private static (string Reader, ContentSourceConfigurationModel Configuration)[] Described()
    {
        using var services = new ServiceCollection().BuildServiceProvider();
        var sources = Addresses.Select(Source).ToArray();

        return
        [
            .. from file in Directory.EnumerateFiles(AppContext.BaseDirectory, "WoD.Sdk.Beta.Be.ScfdAdapters.*.dll")
               from type in Assembly.LoadFrom(file).GetExportedTypes()
               where type is { IsClass: true, IsAbstract: false } && type.IsAssignableTo(typeof(IContentSourceConfigurationProvider))
               let reader = (ISourceAdapter)ActivatorUtilities.CreateInstance(services, type)
               let source = sources.SingleOrDefault(reader.CanServe) ?? throw new InvalidOperationException($"Add an address {type.Name} reads.")
               orderby reader.Key
               select (reader.Key, ((IContentSourceConfigurationProvider)reader).DescribeConfiguration(source)),
        ];
    }

    /// <summary>Takes a schema's texts out and returns what is left of it beside them.</summary>
    private static (string Skeleton, List<string> Values) Texts(JsonElement schema)
    {
        var root = JsonSerializer.SerializeToNode(schema)!;
        List<string> values = [];
        Visit(root);

        return (root.ToJsonString(), values);

        void Visit(JsonNode? node)
        {
            if (node is JsonArray array)
                foreach (var item in array)
                    Visit(item);
            if (node is not JsonObject members)
                return;

            foreach (var (name, value) in members.ToArray())
            {
                if (!TextMembers.Contains(name) || value is not JsonValue text || !text.TryGetValue(out string? words))
                {
                    Visit(value);
                    continue;
                }

                values.Add(words);
                members[name] = "";
            }
        }
    }

    private static ContentSourceModel Source(string address) => new()
    {
        Id = Guid.CreateVersion7(), Key = "sample", ContentPublisherId = Guid.CreateVersion7(), Name = "Sample",
        PlatformInstanceType = new Uri(address).Host switch
        {
            "www.instagram.com" => PlatformInstanceType.Instagram,
            "t.me" => PlatformInstanceType.Telegram,
            _ => PlatformInstanceType.Other,
        }, Url = new Uri(address), ReadMethod = ContentSourceReadMethod.Page,
        RobotsPolicyType = RobotsPolicyType.Obey, RetentionClass = "standard", CapabilityPolicy = new(), Status = ContentSourceStatus.Active,
        StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
    };

    // Composes the internal audience's services and starts none of them.
    private static WebApplicationBuilder ComposedHost()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["Scfd:Sources:Audience"] = "internal";
        builder.Configure();

        return builder;
    }
}
