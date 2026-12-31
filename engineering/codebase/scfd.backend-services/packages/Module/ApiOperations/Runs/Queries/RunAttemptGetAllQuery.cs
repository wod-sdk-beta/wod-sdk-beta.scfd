using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Runs.Queries;

internal sealed record RunAttemptGetAllQuery(
    Guid RunId,
    int Offset,
    int Limit,
    bool IsNewestFirst,
    Caller? Caller) : IQuery<AppResult<IReadOnlyList<RunAttemptModel>>>;
