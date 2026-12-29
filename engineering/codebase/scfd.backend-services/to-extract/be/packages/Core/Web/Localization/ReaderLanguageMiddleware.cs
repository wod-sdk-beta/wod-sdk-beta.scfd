using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Web.Localization;

/// <summary>Names the language of each JSON answer, and tells caches that another reader gets another answer.</summary>
/// <param name="next">The rest of the pipeline.</param>
/// <param name="options">The live validation options, which hold the languages.</param>
internal sealed class ReaderLanguageMiddleware(RequestDelegate next, IOptionsMonitor<ValidationOptions> options)
{
    /// <summary>Runs the pipeline and marks its answer when it starts.</summary>
    /// <param name="context">The current request.</param>
    public Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        context.Response.OnStarting(() =>
        {
            Mark(context);
            return Task.CompletedTask;
        });

        return next(context);
    }

    private void Mark(HttpContext context)
    {
        var translation = options.CurrentValue.Translation;
        var response = context.Response;
        // A 304 names no content type, yet repeats the headers its 200 would carry.
        if (!translation.Enabled || (response.StatusCode != StatusCodes.Status304NotModified && !IsJson(response.ContentType)))
            return;

        response.Headers.Append(HeaderNames.Vary, HeaderNames.AcceptLanguage);
        // A replayed answer already names the language it was stored in.
        if (response.Headers.ContentLanguage.Count == 0)
            response.Headers.ContentLanguage = LanguageOf(context.ReaderCulture(), translation);
    }

    /// <summary>Returns the supported language nearest to the reader's culture, else the default one.</summary>
    private static string LanguageOf(CultureInfo? culture, ValidationTranslationOptions translation)
    {
        for (var candidate = culture; candidate is { Name.Length: > 0 }; candidate = candidate.Parent)
        {
            if (translation.SupportedCultures.Find(language => language.Equals(candidate.Name, StringComparison.OrdinalIgnoreCase)) is { } language)
                return language;
        }

        return culture?.Name ?? translation.DefaultCulture;
    }

    private static bool IsJson(string? contentType) =>
        MediaTypeHeaderValue.TryParse(contentType, out var type) && (type.MatchesMediaType("application/json") || type.Suffix.Equals("json", StringComparison.OrdinalIgnoreCase));
}
