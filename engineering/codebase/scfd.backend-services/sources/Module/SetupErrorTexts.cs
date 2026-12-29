using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module;

/// <summary>Holds the error texts both product setups share.</summary>
internal static class SetupErrorTexts
{
    /// <summary>Holds the text for a source a setup needs whose package this host did not load.</summary>
    internal static readonly ErrorText PackageNotLoaded = ScfdErrorText.Of("content_sources.setup_package_not_loaded",
        en: "The content source '{key}' is not available: its package is not loaded on this host.",
        ru: "Источник «{key}» недоступен: на этом сервере не загружен его пакет.",
        uz: "«{key}» manbasi mavjud emas: uning paketi bu serverda yuklanmagan.");

    /// <summary>Holds the text for a selection whose plan target has no pipeline yet.</summary>
    internal static readonly ErrorText TargetNotPlanned = ScfdErrorText.Of("pipelines.target_not_planned",
        en: "The target '{targetKey}' of '{contentSourceKey}' has no pipeline. Start a host that registers the source's pipeline plan, then run setup again.",
        ru: "У раздела «{targetKey}» источника «{contentSourceKey}» нет конвейера. Запустите сервер, который регистрирует план конвейеров источника, и повторите настройку.",
        uz: "«{contentSourceKey}» manbasining «{targetKey}» bo'limi uchun konveyer yo'q. Manba konveyerlari rejasini ro'yxatdan o'tkazadigan serverni ishga tushiring va sozlashni takrorlang.");
}
