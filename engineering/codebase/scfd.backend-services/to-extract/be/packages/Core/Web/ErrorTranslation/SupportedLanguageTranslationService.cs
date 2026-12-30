using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Web.ErrorTranslation;

/// <summary>Provides error translation that matches the caller's language with the supported ones by name.</summary>
/// <remarks>.NET keeps every culture it is asked for, so a culture is never made from a tag the caller wrote.</remarks>
/// <param name="inner">The translation the answers come from.</param>
/// <param name="options">The live validation options carrying the supported cultures.</param>
internal sealed class SupportedLanguageTranslationService(IErrorTranslationService inner, IOptionsMonitor<ValidationOptions> options) : IErrorTranslationService
{
    /// <inheritdoc />
    public CultureInfo? ResolveCulture(HttpContext context)
    {
        Settle(context);
        return inner.ResolveCulture(context);
    }

    /// <inheritdoc />
    public bool TryTranslate(
        HttpContext context,
        string key,
        IReadOnlyDictionary<string, object?>? arguments,
        [NotNullWhen(true)] out string? message)
    {
        Settle(context);
        return inner.TryTranslate(context, key, arguments, out message);
    }

    /// <inheritdoc />
    public string Translate(HttpContext context, AppError error)
    {
        Settle(context);
        return inner.Translate(context, error);
    }

    /// <inheritdoc />
    public string Translate(HttpContext context, FieldError error)
    {
        Settle(context);
        return inner.Translate(context, error);
    }

    /// <summary>Names the request's language once, in the feature request localization would set.</summary>
    private void Settle(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var translation = options.CurrentValue.Translation;
        if (!translation.Enabled || translation.SupportedCultures.Count == 0 || context.Features.Get<IRequestCultureFeature>() is not null)
            return;

        var language = context.Request.GetTypedHeaders().AcceptLanguage
            .OrderByDescending(entry => entry.Quality ?? 1)
            .Select(entry => translation.SupportedCultures.Find(supported => IsSameLanguage(entry.Value.Value, supported)))
            .FirstOrDefault(supported => supported is not null) ?? translation.DefaultCulture;
        context.Features.Set<IRequestCultureFeature>(new RequestCultureFeature(new RequestCulture(CultureInfo.GetCultureInfo(language)), null));
    }

    /// <summary>Whether one tag is the other or a region or script of it, as <c>uz-Cyrl</c> is of <c>uz</c>.</summary>
    private static bool IsSameLanguage(string? wanted, string supported) =>
        wanted is not null && (IsWithin(wanted, supported) || IsWithin(supported, wanted));

    private static bool IsWithin(string tag, string parent) =>
        tag.StartsWith(parent, StringComparison.OrdinalIgnoreCase) && (tag.Length == parent.Length || tag[parent.Length] == '-');
}
