using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Models;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;

internal sealed record PipelineDiscoveryGetAllQuery(
    Guid PipelineId,
    PipelineDiscoveryPage Page,
    Caller? Caller) : IQuery<AppResult<CursorPage<PipelineDiscoveryModel>>>;
