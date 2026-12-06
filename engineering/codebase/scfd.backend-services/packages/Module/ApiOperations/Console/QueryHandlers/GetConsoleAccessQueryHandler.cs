using Microsoft.Extensions.Options;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Console.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Console.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Console.QueryHandlers;

internal sealed class GetConsoleAccessQueryHandler(IOptions<ScfdConsoleOptions> options)
    : IQueryHandler<GetConsoleAccessQuery, AppResult<ConsoleAccessModel>>
{
    /// <inheritdoc />
    public ValueTask<AppResult<ConsoleAccessModel>> HandleAsync(GetConsoleAccessQuery query, CancellationToken cancellationToken)
    {
        var session = query.Caller is { IsIdentitySession: true } ? query.Caller : null;
        var result = new ConsoleAccessModel(options.Value.IsIdentityEnabled, session is not null, session?.IsOperator ?? false,
            session?.TenantId, session?.Scopes ?? []);

        return ValueTask.FromResult(AppResult<ConsoleAccessModel>.Ok(result));
    }
}
