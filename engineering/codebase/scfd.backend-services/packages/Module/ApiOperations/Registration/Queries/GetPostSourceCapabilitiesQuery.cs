using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;

internal sealed record GetPostSourceCapabilitiesQuery(Guid PostSourceId, Caller? Caller) : IQuery<AppResult<PostSourceCapabilitiesModel>>;
