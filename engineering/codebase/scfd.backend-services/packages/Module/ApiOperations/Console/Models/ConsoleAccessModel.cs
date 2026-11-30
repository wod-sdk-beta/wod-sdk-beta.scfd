namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Console.Models;

internal sealed record ConsoleAccessModel(bool IdentityEnabled, bool HasAccess, bool IsOperator, Guid? TenantId, IReadOnlyList<string> Scopes);
