using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Web.ErrorTranslation;

namespace WoD.Sdk.Beta.Be.Web.Localization;

/// <summary>Answers localized texts in the language error translation picks for the request.</summary>
/// <remarks>Described in <c>localized-texts.md</c>.</remarks>
public static class ReaderLanguageExtensions
{
    /// <summary>Writes a controller's <see cref="LocalizedText"/> and <see cref="LocalizedJson"/> for the reader.</summary>
    /// <param name="services">The service collection to configure.</param>
    public static IServiceCollection AddReaderLanguage(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddErrorTranslation();
        services.AddHttpContextAccessor();
        services.AddOptions<JsonOptions>().Configure<IHttpContextAccessor>(static (options, accessor) =>
        {
            CultureInfo? Culture() => accessor.HttpContext?.ReaderCulture();
            options.JsonSerializerOptions.Converters.Add(new LocalizedTextJsonConverter(Culture));
            options.JsonSerializerOptions.Converters.Add(new LocalizedJsonConverter(Culture));
        });

        return services;
    }

    /// <summary>Marks each JSON answer with its language and as varying by <c>Accept-Language</c>.</summary>
    /// <param name="app">The pipeline, or the branch of the API's paths.</param>
    public static IApplicationBuilder UseReaderLanguage(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        return app.UseMiddleware<ReaderLanguageMiddleware>();
    }

    /// <summary>Returns the culture the request's texts are read in, or null for the default language.</summary>
    /// <param name="context">The current request.</param>
    public static CultureInfo? ReaderCulture(this HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return context.RequestServices.GetRequiredService<IErrorTranslationService>().ResolveCulture(context);
    }
}
