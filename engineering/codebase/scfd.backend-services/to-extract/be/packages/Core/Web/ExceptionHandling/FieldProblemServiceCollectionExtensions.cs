using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoD.Sdk.Beta.Be.Web.ErrorTranslation;
using WoD.Sdk.Beta.Be.Web.ExceptionHandling.Factories;

namespace WoD.Sdk.Beta.Be.Web.ExceptionHandling;

/// <summary>Registers one shape of field errors for validators and model binding.</summary>
public static class FieldProblemServiceCollectionExtensions
{
    /// <summary>Answers binding failures as validation failures are, and writes every field path in camelCase.</summary>
    /// <param name="services">The service collection to configure.</param>
    public static IServiceCollection AddFieldProblems(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddErrorTexts(typeof(RequestErrorTexts).Assembly);
        services.Replace(ServiceDescriptor.Singleton<IAppErrorProblemDetailsFactory, FieldPathProblemDetailsFactory>());
        // After AddControllers, whose own setup assigns the framework's factory.
        services.PostConfigure<ApiBehaviorOptions>(options => options.InvalidModelStateResponseFactory = ModelStateErrorMapper.ToResult);

        return services;
    }
}
