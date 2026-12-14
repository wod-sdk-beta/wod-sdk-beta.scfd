using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Repositories;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Repositories;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Eca;

/// <summary>Registers the ECA repositories over a consumer's context.</summary>
public static class EcaPersistenceServiceCollectionExtensions
{
    /// <summary>Registers the ECA repositories and their validators over <typeparamref name="TContext"/>.</summary>
    /// <typeparam name="TContext">The consumer's context, whose model applies <c>ApplyEcaConfigurations</c>.</typeparam>
    /// <param name="services">The services to add to.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddEcaPersistence<TContext>(this IServiceCollection services)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddFluentValidatorsFromAssemblies(typeof(EcaPersistenceServiceCollectionExtensions).Assembly);
        services.TryAddScoped<IContentPublisherRepository>(provider => new EfContentPublisherRepository(
            provider.GetRequiredService<TContext>(), provider.GetRequiredService<IValidator<ContentPublisherEntity>>()));
        services.TryAddScoped<IContentSourceRepository>(provider => new EfContentSourceRepository(
            provider.GetRequiredService<TContext>(), provider.GetRequiredService<IValidator<ContentSourceEntity>>()));
        services.TryAddScoped<IContentSourceCategoryRepository>(provider => new EfContentSourceCategoryRepository(
            provider.GetRequiredService<TContext>(), provider.GetRequiredService<IValidator<ContentSourceCategoryEntity>>()));
        return services;
    }
}
