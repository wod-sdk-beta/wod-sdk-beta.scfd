using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Console;
using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Console;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Identity.ApiKeys;
using WoD.Sdk.Beta.Be.Identity.Bff;
using WoD.Sdk.Beta.Be.Identity.Core.Organizations;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;

/// <summary>Resolves authenticated service credentials or browser sessions to an SCFD operator or tenant.</summary>
/// <param name="services">The request's services, which hold the tenant and key registry.</param>
/// <param name="options">The service issuer and explicit client grants.</param>
/// <param name="console">The browser session's operator and organization bindings.</param>
public sealed class CallerResolver(
    IServiceProvider services,
    IOptions<ScfdServiceAccessOptions> options,
    IOptions<ScfdConsoleOptions> console)
{
    // Scoped to one request, so its authorization handler and controller share the answer and nothing outlives it.
    private (ClaimsPrincipal User, Caller? Caller)? _answer;

    // Taken only to look up a tenant or a key: building it also builds the store context and the registry's validators.
    private IRegistrationBroker Registry => services.GetRequiredService<IRegistrationBroker>();

    /// <summary>Resolves the caller, or null when the principal has no live SCFD authority.</summary>
    /// <remarks>One instance reads the store once per principal; register it scoped.</remarks>
    /// <param name="user">The authenticated principal.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    public async Task<Caller?> ResolveAsync(ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        if (_answer is { } known && ReferenceEquals(known.User, user))
            return known.Caller;

        var caller = await ReadAsync(user, cancellationToken);
        _answer = (user, caller);
        return caller;
    }

    private async Task<Caller?> ReadAsync(ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        if (console.Value.IsIdentityEnabled && user.Identities.FirstOrDefault(candidate => candidate.IsAuthenticated
            && candidate.AuthenticationType == BffAuthenticationSchemeConstants.Cookie) is { } browser)
            return await ResolveBrowserAsync(browser, cancellationToken);

        if (options.Value.Enabled)
            return await ResolveServiceAsync(user, cancellationToken);

        var identity = user.Identities.FirstOrDefault(candidate => candidate.IsAuthenticated
            && candidate.AuthenticationType == ApiKeyAuthenticationDefaults.Scheme);
        var keyId = identity?.FindFirst(ApiKeyAuthenticationDefaults.KeyIdClaim)?.Value;

        if (keyId == ApiKeyConstants.OperatorKeyId)
            return new Caller(IsOperator: true, TenantId: null) { Scopes = ScfdScopeConstants.All };
        if (keyId is not null)
        {
            if (!Guid.TryParse(keyId, out var id))
                return null;

            return await Registry.GetApiKeyAsync(id, cancellationToken) is Result<ApiKeyModel>.Success { Value: var key }
                ? new Caller(IsOperator: false, TenantId: key.TenantId) { Scopes = [.. key.Scopes.Select(scope => scope.ToText())] }
                : null;
        }

        return null;
    }

    private async Task<Caller?> ResolveBrowserAsync(ClaimsIdentity identity, CancellationToken cancellationToken)
    {
        var settings = console.Value;
        var subject = identity.FindFirst("sub")?.Value;

        if (string.IsNullOrWhiteSpace(subject))
            return null;
        if (settings.OperatorSubjectIds.Contains(subject, StringComparer.Ordinal))
            return new Caller(IsOperator: true, TenantId: null)
            {
                Scopes = ScfdScopeConstants.All,
                IsIdentitySession = true,
            };

        var principal = new ClaimsPrincipal(identity);

        if (!Guid.TryParse(identity.FindFirst(OrganizationClaimTypeConstants.Id)?.Value, out var organizationId)
            || principal.GetOrganizationRole(organizationId) is null
            || !settings.OrganizationTenants.TryGetValue(organizationId.ToString("D"), out var tenantId)
            || await Registry.GetTenantAsync(tenantId, cancellationToken)
                is not Result<TenantModel>.Success { Value.Status: TenantStatus.Active })
            return null;

        var scopes = ScfdScopeConstants.All.Where(scope => scope != ScfdScopeConstants.TenantsManage
            && principal.HasOrganizationPermission(organizationId, settings.PermissionNamespace + ":" + scope)).ToArray();
        return scopes.Length == 0 ? null : new Caller(IsOperator: false, TenantId: tenantId)
        {
            Scopes = scopes,
            IsIdentitySession = true,
        };
    }

    private async Task<Caller?> ResolveServiceAsync(ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        var identity = user.Identities.FirstOrDefault(candidate => candidate.IsAuthenticated
            && candidate.AuthenticationType == ScfdServiceAccessOptions.Scheme);
        var clientId = identity?.FindFirst("client_id")?.Value;

        if (identity is null || clientId is null || clientId != identity.FindFirst("sub")?.Value
            || identity.HasClaim(claim => claim.Type is "sid" or "act")
            || !options.Value.ClientGrants.TryGetValue(clientId, out var grant))
            return null;

        var tokenScopes = identity.FindAll("scope")
            .SelectMany(claim => claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .ToHashSet(StringComparer.Ordinal);
        // Identity scopes are harvest.{noun}-{verb}; the grant and API keys keep the registry's {noun}:{verb} names.
        var scopes = grant.Scopes.Where(scope => tokenScopes.Contains(ScfdScopeConstants.ToIdentityScope(scope))).ToArray();

        if (scopes.Length == 0 || grant.TenantId is { } tenantId
            && await Registry.GetTenantAsync(tenantId, cancellationToken)
                is not Result<TenantModel>.Success { Value.Status: TenantStatus.Active })
            return null;

        return new Caller(grant.IsOperator, grant.TenantId) { Scopes = scopes };
    }
}
