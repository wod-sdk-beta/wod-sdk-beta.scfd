using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Web.ErrorTranslation;

/// <summary>Says a kept sentence in the language of the request that reads it.</summary>
/// <remarks>Described in <c>errors.md</c>.</remarks>
public static class LocalizableTextTranslationExtensions
{
    // No text holds it, so a sentence that comes back with it has no text in the request's language.
    private const char Untranslated = '\0';

    /// <summary>Writes every <see cref="LocalizableText"/> of a controller's answer in the request's language.</summary>
    /// <param name="services">The service collection to configure.</param>
    public static IServiceCollection AddLocalizableTexts(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddErrorTranslation();
        services.AddHttpContextAccessor();
        services.AddOptions<JsonOptions>().Configure<IHttpContextAccessor, IErrorTranslationService>(static (options, accessor, translation) =>
            options.JsonSerializerOptions.Converters.Add(new LocalizableTextJsonConverter(sentence =>
                accessor.HttpContext is { } context ? translation.Translate(context, sentence) : sentence.Text)));

        return services;
    }

    /// <summary>Returns the sentence in the request's language, or as written when a part of it has no text there.</summary>
    /// <param name="translation">The translation.</param>
    /// <param name="context">The current request.</param>
    /// <param name="sentence">The sentence.</param>
    public static string Translate(
        this IErrorTranslationService translation,
        HttpContext context,
        LocalizableText sentence)
    {
        ArgumentNullException.ThrowIfNull(translation);
        ArgumentNullException.ThrowIfNull(sentence);

        if (sentence.Key is not { } key)
            return sentence.Text;

        // Without a culture the text stays as written, whatever its arguments are.
        var arguments = translation.ResolveCulture(context) is null ? sentence.Arguments : Said(translation, context, sentence.Arguments);

        return arguments is null ? sentence.Text : Say(translation, context, key, arguments, sentence.Text);
    }

    /// <summary>Returns the arguments with each sentence among them said, or null when one has no text.</summary>
    private static IReadOnlyDictionary<string, object?>? Said(
        IErrorTranslationService translation,
        HttpContext context,
        IReadOnlyDictionary<string, object?> arguments)
    {
        if (!arguments.Values.Any(value => value is LocalizableText))
            return arguments;

        var said = new Dictionary<string, object?>(arguments.Count, StringComparer.Ordinal);
        foreach (var (name, value) in arguments)
        {
            if (value is not LocalizableText { Key: { } key } sentence)
            {
                said[name] = value;
                continue;
            }

            if (Said(translation, context, sentence.Arguments) is not { } inner)
                return null;

            var text = Say(translation, context, key, inner, Untranslated.ToString());
            if (text.Contains(Untranslated, StringComparison.Ordinal))
                return null;

            said[name] = text;
        }

        return said;
    }

    /// <summary>Asks as a field error: that way ends in the authored message, never in the text of an error type.</summary>
    private static string Say(
        IErrorTranslationService translation,
        HttpContext context,
        string key,
        IReadOnlyDictionary<string, object?> arguments,
        string text) =>
        translation.Translate(context, new FieldError { Property = string.Empty, Code = key, Message = text, Params = arguments! });
}
