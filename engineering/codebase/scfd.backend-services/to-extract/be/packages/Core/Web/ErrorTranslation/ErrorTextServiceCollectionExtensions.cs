using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Web.ErrorTranslation;

/// <summary>Registers declared error texts and the standard validators' texts with error translation.</summary>
public static class ErrorTextServiceCollectionExtensions
{
    // One dictionary per assembly and language, so registering an assembly again keeps one registration.
    private static readonly ConcurrentDictionary<Assembly, IReadOnlyDictionary<string, FrozenDictionary<string, string>>> Declared = new();

    /// <summary>Registers the translations of every <see cref="ErrorText"/> the assemblies declare.</summary>
    /// <param name="services">The service collection to configure.</param>
    /// <param name="assemblies">The assemblies; one that declares no text registers nothing.</param>
    public static IServiceCollection AddErrorTexts(this IServiceCollection services, params Assembly[] assemblies)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(assemblies);

        foreach (var assembly in assemblies)
        {
            foreach (var (language, messages) in Declared.GetOrAdd(assembly, ByLanguage))
                services.AddErrorTexts(language, messages);
        }

        return services;
    }

    /// <summary>Registers short Russian and Uzbek texts, without a field name, for the standard validator codes.</summary>
    /// <param name="services">The service collection to configure.</param>
    public static IServiceCollection AddValidatorTexts(this IServiceCollection services) =>
        services.AddErrorTexts("ru", ValidatorTextConstants.Russian).AddErrorTexts("uz", ValidatorTextConstants.Uzbek);

    /// <summary>Registers error translation that reads only the supported languages out of <c>Accept-Language</c>.</summary>
    /// <param name="services">The service collection to configure.</param>
    public static IServiceCollection AddSupportedLanguageTranslation(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddErrorTranslation();
        return services.Replace(ServiceDescriptor.Singleton<IErrorTranslationService>(static provider =>
        {
            var options = provider.GetRequiredService<IOptionsMonitor<ValidationOptions>>();
            return new SupportedLanguageTranslationService(new ErrorTranslationService(options, provider.GetServices<ErrorTextSpec>()), options);
        }));
    }

    private static FrozenDictionary<string, FrozenDictionary<string, string>> ByLanguage(Assembly assembly) =>
        assembly.DeclaredErrorTexts()
            .SelectMany(text => text.Translations, (text, translation) => (Language: translation.Key, text.Key, Template: translation.Value))
            .GroupBy(entry => entry.Language, StringComparer.OrdinalIgnoreCase)
            .ToFrozenDictionary(
                language => language.Key,
                language => language.ToFrozenDictionary(entry => entry.Key, entry => entry.Template, StringComparer.Ordinal),
                StringComparer.OrdinalIgnoreCase);
}
