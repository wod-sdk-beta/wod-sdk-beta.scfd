using Microsoft.AspNetCore.Authorization;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;

/// <summary>Authorizes a live SCFD caller and its granted scopes.</summary>
public sealed class ScfdAccessAuthorizationHandler(CallerResolver callers, IHttpContextAccessor contexts)
    : AuthorizationHandler<ScfdAccessRequirement>
{
    /// <inheritdoc />
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, ScfdAccessRequirement requirement)
    {
        var cancellationToken = contexts.HttpContext?.RequestAborted ?? CancellationToken.None;
        var caller = await callers.ResolveAsync(context.User, cancellationToken);

        if (caller is null || (requirement.RequireOperator && !caller.IsOperator))
            return;

        if (requirement.Scope is null || caller.Scopes.Contains(requirement.Scope, StringComparer.Ordinal)
            || (requirement.AllowIdentitySession && caller.IsIdentitySession))
            context.Succeed(requirement);
    }
}
