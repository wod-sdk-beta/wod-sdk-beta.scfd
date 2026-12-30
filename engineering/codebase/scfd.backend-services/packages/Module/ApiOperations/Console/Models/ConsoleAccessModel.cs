namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Console.Models;

internal sealed record ConsoleAccessModel(
    bool IsIdentityEnabled,
    bool HasAccess,
    bool IsOperator,
    Guid? TenantId,
    IReadOnlyList<string> Scopes);
