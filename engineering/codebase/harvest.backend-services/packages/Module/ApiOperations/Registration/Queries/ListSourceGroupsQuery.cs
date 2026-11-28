using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Harvest.Sources;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Registration.Queries;

internal sealed record ListSourceGroupsQuery(Guid ContainerId, Caller? Caller) : IQuery<AppResult<IReadOnlyList<SourceGroupModel>>>;
