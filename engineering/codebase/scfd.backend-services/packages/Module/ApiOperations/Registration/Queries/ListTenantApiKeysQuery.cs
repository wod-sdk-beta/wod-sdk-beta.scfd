using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Registration.Queries;

internal sealed record ListTenantApiKeysQuery(Guid TenantId) : IQuery<AppResult<IReadOnlyList<ApiKeyModel>>>;
