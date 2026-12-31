using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;

internal sealed record PipelineStageGetAllQuery(Guid PipelineId, Caller? Caller) : IQuery<AppResult<IReadOnlyList<PipelineStageModel>>>;
