using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Tenants.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Maps an <see cref="ApiKeyScopeType"/> to the scope text the key table holds, and back.</summary>
internal static class ApiKeyScopeExtensions
{
    /// <summary>Returns the scope text, one of <see cref="Tenants.ScfdScopeConstants.TenantScopes"/>.</summary>
    internal static string ToText(this ApiKeyScopeType scope)
    {
        return EnumWireMap<ApiKeyScopeType>.ToText(scope);
    }

    /// <summary>Returns the scope of a stored text; the issue that wrote it admits tenant scopes only.</summary>
    internal static ApiKeyScopeType Parse(string text)
    {
        return EnumWireMap<ApiKeyScopeType>.Parse(text);
    }
}
