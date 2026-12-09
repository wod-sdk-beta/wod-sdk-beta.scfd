using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;

internal sealed record ListPipelineDiscoveriesQuery(
    Guid PipelineId,
    string? Status,
    int Offset,
    int Limit,
    Caller? Caller) : IQuery<AppResult<IReadOnlyList<PipelineDiscoveryModel>>>;
