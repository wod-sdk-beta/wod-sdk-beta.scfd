using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Options;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Declarations;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.Declarations;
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

namespace ScfdSources.Tests.E2E;

/// <summary>Registers the sources the deployed host leaves out.</summary>
internal static class EverySource
{
    private static readonly OcharoRegisteredSources Ocharo = new(
        OcharoContentSourceRegistry.Current.ContentPublishers.Select(publisher => publisher.Id).ToHashSet(StringComparer.Ordinal),
        Enum.GetValues<PlatformInstanceType>().ToHashSet());

    private static readonly MarketplaceRegisteredSites Marketplace = new(
        MarketplaceProfiles.All.SelectMany(profile => profile.Searches).Select(search => search.Site.Key).ToHashSet(StringComparer.Ordinal));

    private static readonly ContentPackageDeclaration[] Deployed = [AfishaContentPackage.Declaration, OlxContentPackage.Declaration];

    /// <summary>Gets the specs of the sources Ocharo's setup provisions by default, as its provisioner builds them.</summary>
    /// <remarks>The deployed packages of Afisha and OLX declare the sources they own, so the lists hold the others.</remarks>
    internal static IReadOnlyList<ContentSourceSpec> OcharoDefaultSpecs { get; } = Unclaimed(
        OcharoContentSourceRegistry.Current.Routes(includeInstagram: false).Select(route => OcharoContentSourceProvisioner.SpecOf(route)));

    /// <summary>Gets the specs of every Ocharo source, with the Instagram and the selected channels.</summary>
    internal static IReadOnlyList<ContentSourceSpec> OcharoSpecs { get; } = Unclaimed(OcharoContentSourceRegistry.Current
        .Routes(includeInstagram: true, OcharoContentSourceRegistry.Current.ContentPublishers.Select(publisher => publisher.Id).ToHashSet(StringComparer.Ordinal))
        .Select(route => OcharoContentSourceProvisioner.SpecOf(route)));

    /// <summary>Gets the specs of every marketplace site's source, as the marketplace provisioner builds them.</summary>
    internal static IReadOnlyList<ContentSourceSpec> MarketplaceSpecs { get; } = Unclaimed(MarketplaceProfiles.All
        .SelectMany(profile => profile.Searches).Select(search => search.Site).Distinct().Select(site => MarketplaceProvisioner.SpecOf(site)));

    /// <summary>Gets the specs of every source in <see cref="OcharoSpecs"/> and <see cref="MarketplaceSpecs"/>.</summary>
    internal static IReadOnlyList<ContentSourceSpec> Specs { get; } = [.. OcharoSpecs.Concat(MarketplaceSpecs).DistinctBy(spec => spec.Key)];

    /// <summary>Adds every reader the host leaves out, Instagram, every registered set and a package per source.</summary>
    /// <param name="services">The host's services.</param>
    /// <param name="configuration">The host's configuration that Instagram's settings come from, or none.</param>
    internal static IServiceCollection AddEveryRegisteredSource(this IServiceCollection services, IConfiguration? configuration = null)
    {
        return services.AddEveryRegisteredSourceWithoutPackages(configuration).AddSourcePackages(Specs);
    }

    /// <summary>Loads the package of each given source and binds its reader, as a source's own registration does.</summary>
    /// <remarks>A source of Afisha's or OLX's publisher joins the deployed package of that publisher.</remarks>
    /// <param name="services">The host's services, after the deployed packages were added.</param>
    /// <param name="specs">The specs of the sources to load, as the provisioners build them.</param>
    internal static IServiceCollection AddSourcePackages(this IServiceCollection services, IEnumerable<ContentSourceSpec> specs)
    {
        ContentSourceSpec[] wanted = [.. specs];
        services.AddReadersOf(wanted);

        foreach (var package in Deployed)
        {
            var publishers = package.ContentPublishers.Select(spec => spec.Key).ToHashSet();
            ContentSourceSpec[] extra = [.. wanted.Where(spec => publishers.Contains(spec.ContentPublisherKey))];
            var registered = services.FirstOrDefault(item => item.ServiceType == typeof(ContentPackageDeclaration)
                && ReferenceEquals(item.ImplementationInstance, package));

            if (extra.Length == 0 || registered is null)
                continue;

            services.Remove(registered);
            services.AddSingleton(package with { ContentSources = [.. package.ContentSources, .. extra] });
        }

        var deployed = Deployed.SelectMany(package => package.ContentPublishers).Select(spec => spec.Key).ToHashSet();
        var own = wanted.Where(spec => !deployed.Contains(spec.ContentPublisherKey));

        foreach (var publisher in own.GroupBy(spec => spec.ContentPublisherKey.Value, StringComparer.Ordinal))
            services.AddTestContentPackage(publisher.Key, PublisherNameOf(publisher.Key), publisher);

        return services;
    }

    /// <summary>Gets the specs of the Ocharo sources that belong to the given publishers of its registry.</summary>
    /// <param name="publisherIds">The ids of the publishers in the registry.</param>
    internal static IEnumerable<ContentSourceSpec> OcharoSpecsOf(params string[] publisherIds)
    {
        return OcharoSpecs.Where(spec => publisherIds.Contains(spec.ContentPublisherKey.Value));
    }

    /// <summary>Gets the specs of the marketplace sources that the sites of a profile read.</summary>
    /// <param name="profile">The marketplace profile.</param>
    internal static IEnumerable<ContentSourceSpec> MarketplaceSpecsOf(MarketplaceProfile profile)
    {
        var keys = profile.Searches.Select(search => MarketplaceProvisioner.SpecOf(search.Site).Key).ToHashSet();

        return MarketplaceSpecs.Where(spec => keys.Contains(spec.Key));
    }

    private static string PublisherNameOf(string key)
    {
        return OcharoContentSourceRegistry.Current.ContentPublishers.FirstOrDefault(
            publisher => publisher.Id == key)?.Name
            ?? MarketplaceProfiles.All.SelectMany(profile => profile.Searches).Select(search => search.Site)
                .FirstOrDefault(site => site.Key == key)?.ContentPublisher
            ?? key;
    }

    /// <summary>Adds the shared readers, Instagram and every registered set, but loads no package.</summary>
    /// <param name="services">The host's services.</param>
    /// <param name="configuration">The host's configuration that Instagram's settings come from, or none.</param>
    internal static IServiceCollection AddEveryRegisteredSourceWithoutPackages(this IServiceCollection services, IConfiguration? configuration = null)
    {
        services.AddScfdWebBroker<TelegramSourceAdapter, TelegramPreviewCaptureReader>(ContentSourceReadMethod.Page);
        services.BindEveryGenericReader();
        services.AddScfdInstagram();
        if (configuration is not null)
            services.AddValidatedSettings<InstagramOptions>(configuration, "Scfd:Instagram", static _ => { });
        services.AddSingleton(Ocharo);
        services.AddSingleton(Marketplace);

        return services;
    }

    /// <summary>Adds the reader of each site the host leaves out, bound to the sources the packages declare.</summary>
    /// <param name="services">The host's services.</param>
    /// <param name="specs">The specs of the sources the packages declare.</param>
    private static void AddReadersOf(this IServiceCollection services, IReadOnlyList<ContentSourceSpec> specs)
    {
        services.AddReaderOf<AnonsSourceAdapter, AnonsCaptureReader>(specs);
        services.AddReaderOf<CraftfairSourceAdapter, CraftfairCaptureReader>(specs);
        services.AddReaderOf<CaexSourceAdapter, CaexCaptureReader>(specs);
        services.AddReaderOf<UzexpocentreSourceAdapter, UzexpocentreCaptureReader>(specs);
        services.AddReaderOf<BirBirSourceAdapter, BirBirCaptureReader>(specs);
        services.AddReaderOf<DomtutSourceAdapter, DomtutCaptureReader>(specs);
        services.AddReaderOf<HataSourceAdapter, HataCaptureReader>(specs);
        services.AddReaderOf<RealtingSourceAdapter, RealtingCaptureReader>(specs);
        services.AddReaderOf<Realt24SourceAdapter, Realt24CaptureReader>(specs);
        services.AddReaderOf<SalomUySourceAdapter, SalomUyCaptureReader>(specs);
        services.AddReaderOf<ImmoSourceAdapter, ImmoCaptureReader>(specs);
        services.AddReaderOf<EtagiSourceAdapter, EtagiCaptureReader>(specs);
        services.AddReaderOf<UyborSourceAdapter, UyborCaptureReader>(specs);
        services.AddReaderOf<JoymeeSourceAdapter, JoymeeCaptureReader>(specs);
    }

    private static ContentSourceSpec[] Unclaimed(IEnumerable<ContentSourceSpec?> specs)
    {
        var claimed = Deployed.SelectMany(package => package.ContentSources).Select(spec => spec.Key).ToHashSet();

        return [.. specs.OfType<ContentSourceSpec>().Where(spec => !claimed.Contains(spec.Key)).DistinctBy(spec => spec.Key)];
    }
}
