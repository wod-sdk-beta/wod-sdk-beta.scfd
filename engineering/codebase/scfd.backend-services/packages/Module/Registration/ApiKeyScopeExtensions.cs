using System.Text.Json;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Maps an <see cref="ApiKeyScopeType"/> to the scope text the key table and the access checks hold, and back.</summary>
internal static class ApiKeyScopeExtensions
{
    private static readonly Dictionary<ApiKeyScopeType, string> Texts =
        Enum.GetValues<ApiKeyScopeType>().ToDictionary(value => value, value => JsonSerializer.SerializeToElement(value).GetString()!);

    private static readonly Dictionary<string, ApiKeyScopeType> Values = Texts.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.Ordinal);

    /// <summary>Returns the scope text: its wire string, one of <see cref="Tenants.ScfdScopeConstants.TenantScopes"/>.</summary>
    internal static string ToText(this ApiKeyScopeType scope) => Texts[scope];

    /// <summary>Returns the scope of a stored text; the issue that wrote it admits tenant scopes only.</summary>
    internal static ApiKeyScopeType Parse(string text) => Values[text];
}
