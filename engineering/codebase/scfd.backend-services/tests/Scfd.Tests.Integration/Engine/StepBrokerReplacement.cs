using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Tests.Integration.Engine;

/// <summary>Puts a test's own brokers in the place of a registered reader's steps, since a step has one broker.</summary>
internal static class StepBrokerReplacement
{
    /// <summary>Replaces the brokers registered so far for the steps the given brokers run.</summary>
    /// <param name="services">The host's services, with the reader registered.</param>
    /// <param name="brokers">The test's brokers; call this once for all of them.</param>
    internal static IServiceCollection ReplaceStepBrokers(this IServiceCollection services, params Func<IServiceProvider, IStepBroker>[] brokers)
    {
        ServiceDescriptor[] held = [.. services.Where(item => item.ServiceType == typeof(IStepBroker))];

        return services.AddScoped<IEnumerable<IStepBroker>>(provider =>
        {
            IStepBroker[] own = [.. brokers.Select(create => create(provider))];

            return [.. held.Select(item => Create(item, provider))
                .Where(broker => own.All(other => (other.AdapterKey, other.StepKey) != (broker.AdapterKey, broker.StepKey))), .. own];
        });
    }

    private static IStepBroker Create(ServiceDescriptor item, IServiceProvider provider)
    {
        return (IStepBroker)(item.ImplementationInstance ?? item.ImplementationFactory?.Invoke(provider)
            ?? ActivatorUtilities.CreateInstance(provider, item.ImplementationType!));
    }
}
