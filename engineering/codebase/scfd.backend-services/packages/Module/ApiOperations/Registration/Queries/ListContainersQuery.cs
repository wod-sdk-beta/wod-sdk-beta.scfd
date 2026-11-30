using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Containers;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;

internal sealed record ListContainersQuery(Guid? TenantId, Caller? Caller) : IQuery<AppResult<IReadOnlyList<ContainerModel>>>;
