using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Foundation.Options;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Readers;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Anons;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.BirBir;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Caex;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Craftfair;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Domtut;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Etagi;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Hata;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Immo;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Instagram;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Joymee;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Realt24;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Realting;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.SalomUy;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Telegram;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Uybor;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Uzexpocentre;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Enums;

namespace ScfdSources.Tests.E2E;

/// <summary>Registers the sources the deployed host leaves out, for the host tests that exercise one of them: the host registers
/// Afisha's and OLX's websites only, and a test registers every other reader, Instagram and the registered sets of every source itself.</summary>
internal static class EverySource
{
    private static readonly OcharoRegisteredSources Ocharo = new(
        OcharoPostSourceRegistry.Current.PostPublishers.Select(publisher => publisher.Id).ToHashSet(StringComparer.Ordinal),
        Enum.GetValues<PostSourceType>().ToHashSet());

    private static readonly MarketplaceRegisteredSites Marketplace = new(
        MarketplaceProfiles.All.SelectMany(profile => profile.Searches).Select(search => search.Site.Key).ToHashSet(StringComparer.Ordinal));

    /// <summary>Adds every reader the host does not register, Instagram and the registered sets of every source, which the provisioners read.</summary>
    /// <param name="services">The host's services.</param>
    /// <param name="configuration">The host's configuration, which Instagram's settings are validated from, or none to leave them unvalidated.</param>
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
