using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Options;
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
using WoD.Sdk.Beta.Be.Eca.SocialMedia.PostSources.Enums;

namespace ScfdSources.Tests.E2E;

/// <summary>Registers the sources the deployed host leaves out, for host tests that exercise one of them.</summary>
internal static class EverySource
{
    private static readonly OcharoRegisteredSources Ocharo = new(
        OcharoPostSourceRegistry.Current.PostPublishers.Select(publisher => publisher.Id).ToHashSet(StringComparer.Ordinal),
        Enum.GetValues<PostSourceType>().ToHashSet());

    private static readonly MarketplaceRegisteredSites Marketplace = new(
        MarketplaceProfiles.All.SelectMany(profile => profile.Searches).Select(search => search.Site.Key).ToHashSet(StringComparer.Ordinal));

    /// <summary>Adds every reader the host leaves out, Instagram and every source's registered sets.</summary>
    /// <param name="services">The host's services.</param>
    /// <param name="configuration">The host's configuration that Instagram's settings come from, or none.</param>
    internal static IServiceCollection AddEveryRegisteredSource(this IServiceCollection services, IConfiguration? configuration = null)
    {
        services.AddScfdWebBroker<AnonsSourceAdapter, AnonsCaptureReader>();
        services.AddScfdWebBroker<CraftfairSourceAdapter, CraftfairCaptureReader>();
        services.AddScfdWebBroker<CaexSourceAdapter, CaexCaptureReader>();
        services.AddScfdWebBroker<UzexpocentreSourceAdapter, UzexpocentreCaptureReader>();
        services.AddScfdWebBroker<TelegramSourceAdapter, TelegramPreviewCaptureReader>();
        services.AddScfdWebBroker<BirBirSourceAdapter, BirBirCaptureReader>();
        services.AddScfdWebBroker<DomtutSourceAdapter, DomtutCaptureReader>();
        services.AddScfdWebBroker<HataSourceAdapter, HataCaptureReader>();
        services.AddScfdWebBroker<RealtingSourceAdapter, RealtingCaptureReader>();
        services.AddScfdWebBroker<Realt24SourceAdapter, Realt24CaptureReader>();
        services.AddScfdWebBroker<SalomUySourceAdapter, SalomUyCaptureReader>();
        services.AddScfdWebBroker<ImmoSourceAdapter, ImmoCaptureReader>();
        services.AddScfdWebBroker<EtagiSourceAdapter, EtagiCaptureReader>();
        services.AddScfdWebBroker<UyborSourceAdapter, UyborCaptureReader>();
        services.AddScfdWebBroker<JoymeeSourceAdapter, JoymeeCaptureReader>();
        services.AddScfdInstagram();
        if (configuration is not null)
            services.AddValidatedSettings<InstagramOptions>(configuration, "Scfd:Instagram", static _ => { });
        services.AddSingleton(Ocharo);
        services.AddSingleton(Marketplace);

        return services;
    }
}
