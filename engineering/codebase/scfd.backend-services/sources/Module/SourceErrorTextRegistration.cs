using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha;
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
using WoD.Sdk.Beta.Be.ScfdAdapters.Realt24;
using WoD.Sdk.Beta.Be.ScfdAdapters.Realting;
using WoD.Sdk.Beta.Be.ScfdAdapters.SalomUy;
using WoD.Sdk.Beta.Be.ScfdAdapters.Telegram;
using WoD.Sdk.Beta.Be.ScfdAdapters.Uybor;
using WoD.Sdk.Beta.Be.ScfdAdapters.Uzexpocentre;
using WoD.Sdk.Beta.Be.Web.ErrorTranslation;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module;

/// <summary>Registers the translations of what the source adapters and their readers say.</summary>
internal static class SourceErrorTextRegistration
{
    /// <summary>Registers the texts of this composition and of its adapters; a second call adds nothing.</summary>
    /// <param name="services">The host services.</param>
    internal static IServiceCollection AddSourceErrorTexts(this IServiceCollection services) => services.AddErrorTexts(
        typeof(SourceErrorTextRegistration).Assembly, typeof(AfishaCaptureReader).Assembly, typeof(AnonsCaptureReader).Assembly,
        typeof(BirBirCaptureReader).Assembly, typeof(CaexCaptureReader).Assembly, typeof(CraftfairCaptureReader).Assembly,
        typeof(DomtutCaptureReader).Assembly, typeof(EtagiCaptureReader).Assembly, typeof(HataCaptureReader).Assembly,
        typeof(ImmoCaptureReader).Assembly, typeof(InstagramCaptureReader).Assembly, typeof(JoymeeCaptureReader).Assembly,
        typeof(OlxCaptureReader).Assembly, typeof(Realt24CaptureReader).Assembly, typeof(RealtingCaptureReader).Assembly,
        typeof(SalomUyCaptureReader).Assembly, typeof(TelegramPreviewCaptureReader).Assembly, typeof(UyborCaptureReader).Assembly,
        typeof(UzexpocentreCaptureReader).Assembly);
}
