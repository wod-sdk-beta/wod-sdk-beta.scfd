using System.Reflection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Status.Queries;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Status.QueryHandlers;

internal sealed class GetSystemStatusQueryHandler(IHostEnvironment environment, IOptions<ScfdEngineOptions> worker)
    : IQueryHandler<GetSystemStatusQuery, AppResult<SystemStatusModel>>
{
    /// <inheritdoc />
    public ValueTask<AppResult<SystemStatusModel>> HandleAsync(GetSystemStatusQuery query, CancellationToken cancellationToken)
    {
        var version = Assembly.Load(environment.ApplicationName)
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";
        var result = new SystemStatusModel(version, worker.Value.Enabled);

        return ValueTask.FromResult(AppResult<SystemStatusModel>.Ok(result));
    }
}
