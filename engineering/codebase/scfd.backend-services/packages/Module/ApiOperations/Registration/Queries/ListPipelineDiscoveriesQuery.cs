using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;

internal sealed record ListPipelineDiscoveriesQuery(
    Guid PipelineId,
    string? Status,
    int Offset,
    int Limit,
    Caller? Caller) : IQuery<AppResult<IReadOnlyList<PipelineDiscoveryModel>>>;
