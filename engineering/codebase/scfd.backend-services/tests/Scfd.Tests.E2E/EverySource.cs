using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Options;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.ScfdAdapters.Anons;
using WoD.Sdk.Beta.Be.ScfdAdapters.BirBir;
using WoD.Sdk.Beta.Be.ScfdAdapters.Caex;
using WoD.Sdk.Beta.Be.ScfdAdapters.Craftfair;
using WoD.Sdk.Beta.Be.ScfdAdapters.Domtut;
using WoD.Sdk.Beta.Be.ScfdAdapters.Etagi;
using WoD.Sdk.Beta.Be.ScfdAdapters.Hata;
using WoD.Sdk.Beta.Be.ScfdAdapters.Immo;
using WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;
using WoD.Sdk.Beta.Be.ScfdAdapters.Joymee;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using WoD.Sdk.Beta.Be.ScfdAdapters.Realt24;
using WoD.Sdk.Beta.Be.ScfdAdapters.Realting;
using WoD.Sdk.Beta.Be.ScfdAdapters.SalomUy;
using WoD.Sdk.Beta.Be.ScfdAdapters.Telegram;
using WoD.Sdk.Beta.Be.ScfdAdapters.Uybor;
using WoD.Sdk.Beta.Be.ScfdAdapters.Uzexpocentre;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace Scfd.Tests.E2E;

/// <summary>Registers the sources the deployed host leaves out, with a package for each marketplace site.</summary>
internal static class EverySource
{
    private static readonly OcharoRegisteredSources Ocharo = new(
        OcharoContentSourceRegistry.Current.ContentPublishers.Select(publisher => publisher.Id).ToHashSet(StringComparer.Ordinal),
        Enum.GetValues<PlatformInstanceType>().ToHashSet());

    private static readonly MarketplaceRegisteredSites Marketplace = new(
        MarketplaceProfiles.All.SelectMany(profile => profile.Searches).Select(search => search.Site.Key).ToHashSet(StringComparer.Ordinal));

    private static readonly ContentSourceSpec[] MarketplaceSpecs = [.. MarketplaceProfiles.All
        .SelectMany(profile => profile.Searches).Select(search => search.Site).Distinct().Select(SpecOf)];

    /// <summary>Adds the readers the host leaves out, Instagram, the registered sets and each site's package.</summary>
    /// <param name="services">The host's services.</param>
    /// <param name="configuration">The host's configuration that Instagram's settings come from, or none.</param>
    internal static IServiceCollection AddEveryRegisteredSource(this IServiceCollection services, IConfiguration? configuration = null)
    {
        services.AddReaderOf<AnonsSourceAdapter, AnonsCaptureReader>(MarketplaceSpecs);
        services.AddReaderOf<CraftfairSourceAdapter, CraftfairCaptureReader>(MarketplaceSpecs);
        services.AddReaderOf<CaexSourceAdapter, CaexCaptureReader>(MarketplaceSpecs);
        services.AddReaderOf<UzexpocentreSourceAdapter, UzexpocentreCaptureReader>(MarketplaceSpecs);
        services.AddScfdWebBroker<TelegramSourceAdapter, TelegramPreviewCaptureReader>(ContentSourceReadMethod.Page);
        services.AddReaderOf<BirBirSourceAdapter, BirBirCaptureReader>(MarketplaceSpecs);
        services.AddReaderOf<DomtutSourceAdapter, DomtutCaptureReader>(MarketplaceSpecs);
        services.AddReaderOf<HataSourceAdapter, HataCaptureReader>(MarketplaceSpecs);
        services.AddReaderOf<RealtingSourceAdapter, RealtingCaptureReader>(MarketplaceSpecs);
        services.AddReaderOf<Realt24SourceAdapter, Realt24CaptureReader>(MarketplaceSpecs);
        services.AddReaderOf<SalomUySourceAdapter, SalomUyCaptureReader>(MarketplaceSpecs);
        services.AddReaderOf<ImmoSourceAdapter, ImmoCaptureReader>(MarketplaceSpecs);
        services.AddReaderOf<EtagiSourceAdapter, EtagiCaptureReader>(MarketplaceSpecs);
        services.AddReaderOf<UyborSourceAdapter, UyborCaptureReader>(MarketplaceSpecs);
        services.AddReaderOf<JoymeeSourceAdapter, JoymeeCaptureReader>(MarketplaceSpecs);
        services.AddScfdInstagram();
        if (configuration is not null)
            services.AddValidatedSettings<InstagramOptions>(configuration, "Scfd:Instagram", static _ => { });
        services.AddSingleton(Ocharo);
        services.AddSingleton(Marketplace);

        return services.AddMarketplacePackages();
    }

    /// <summary>Loads a package for each marketplace site the host's own packages do not already declare.</summary>
    /// <param name="services">The host's services, after its own packages were added.</param>
    private static IServiceCollection AddMarketplacePackages(this IServiceCollection services)
    {
        ContentPackageDeclaration[] loaded = [.. services.Where(item => item.ServiceType == typeof(ContentPackageDeclaration))
            .Select(item => (ContentPackageDeclaration)item.ImplementationInstance!)];
        var sources = loaded.SelectMany(package => package.ContentSources).Select(spec => spec.Key).ToHashSet();
        var publishers = loaded.SelectMany(package => package.ContentPublishers).Select(spec => spec.Key).ToHashSet();

        return services.AddTestContentPackages(MarketplaceSpecs
            .Where(spec => !sources.Contains(spec.Key) && !publishers.Contains(spec.ContentPublisherKey)));
    }

    /// <summary>Builds a site's source spec as the marketplace provisioner does.</summary>
    /// <param name="site">The marketplace site.</param>
    private static ContentSourceSpec SpecOf(MarketplaceSite site)
    {
        return new()
        {
            Key = new ContentSourceKey($"{site.Key}_{site.SourceKeySuffix}"),
            ContentPublisherKey = new OrganizationKey(site.Key),
            Name = site.Name,
            PlatformInstanceType = PlatformInstanceType.Other,
            Url = new Uri(site.IsImportOnly ? $"https://{site.Host}{ContentSourceImportConstants.Path}" : $"https://{site.Host}/"),
            ReadMethod = site.ReadMethod,
        };
    }
}
