using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;

internal sealed record TenantApiKeyGetAllQuery(Guid TenantId) : IQuery<AppResult<IReadOnlyList<ApiKeyModel>>>;
