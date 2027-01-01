using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Tests.Shared;

/// <summary>Binds the readers of a test host to the sources it declares.</summary>
public static class SourceReaderBindings
{
    /// <summary>Makes an adapter the one reader of a source; the test's earlier reader of that source goes.</summary>
    /// <param name="services">The host's services.</param>
    /// <param name="adapter">The adapter.</param>
    /// <param name="contentSourceKey">The source's key.</param>
    public static IServiceCollection UseReader(
        this IServiceCollection services,
        ISourceAdapter adapter,
        string contentSourceKey)
    {
        ArgumentNullException.ThrowIfNull(services);

        var key = new ContentSourceKey(contentSourceKey);
        foreach (var held in services.Where(item => item.ImplementationInstance is SourceReaderBinding { ContentSourceKey: { } bound } && bound == key).ToArray())
            services.Remove(held);

        return services.AddSingleton(adapter).AddSingleton(new SourceReaderBinding(adapter, key));
    }

    /// <summary>Leaves every plain website the host declares to the generic readers.</summary>
    /// <param name="services">The host's services, with the readers registered.</param>
    public static IServiceCollection BindEveryGenericReader(this IServiceCollection services)
    {
        return services.BindGenericReaders(ContentSourceReadMethod.Page, ContentSourceReadMethod.Sitemap, ContentSourceReadMethod.Feed);
    }

    /// <summary>Lets an adapter serve every source it can read that no binding names, whatever its read method.</summary>
    /// <remarks>For a host whose test declares its sources after the start, when nothing can be bound by key.</remarks>
    /// <param name="services">The host's services.</param>
    /// <param name="adapter">The adapter.</param>
    public static IServiceCollection AddSharedReader(this IServiceCollection services, ISourceAdapter adapter)
    {
        ArgumentNullException.ThrowIfNull(services);

        foreach (var readMethod in Enum.GetValues<ContentSourceReadMethod>())
            services.AddSingleton(new SourceReaderBinding(adapter, readMethod));

        return services.AddSingleton(adapter);
    }

    /// <summary>Registers a site's broker for each of the declared sources its adapter can read; none for no source.</summary>
    /// <typeparam name="TAdapter">The site's adapter.</typeparam>
    /// <typeparam name="TReader">The site's reader.</typeparam>
    /// <param name="services">The host's services.</param>
    /// <param name="declared">The specs of the sources the host's packages declare.</param>
    public static IServiceCollection AddReaderOf<TAdapter, TReader>(this IServiceCollection services, IEnumerable<ContentSourceSpec> declared)
        where TAdapter : class, ISourceAdapter, new()
        where TReader : class, ICaptureReader
    {
        var adapter = new TAdapter();
        ContentSourceKey[] keys = [.. declared.Where(spec => adapter.CanServe(SourceReaderRules.ModelOf(spec))).Select(spec => spec.Key).Distinct()];
        if (keys.Length > 0)
            services.AddScfdWebBroker<TAdapter, TReader>(keys[0]);
        foreach (var key in keys.Skip(1))
            services.AddSingleton(provider => new SourceReaderBinding(provider.GetRequiredService<TAdapter>(), key));

        return services;
    }
}
