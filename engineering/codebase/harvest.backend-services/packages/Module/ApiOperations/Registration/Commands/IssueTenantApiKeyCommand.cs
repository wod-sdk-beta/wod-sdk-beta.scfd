using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Registration.Commands;

internal sealed record IssueTenantApiKeyCommand(Guid TenantId, ApiKeyIssue Issue) : ICommand<AppResult<IssuedApiKeyModel>>;
