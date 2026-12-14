using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;

internal sealed record GetContentSourceQuery(Guid ContentSourceId, Caller? Caller) : IQuery<AppResult<ContentSourceModel>>;
