using WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using WoW.Two.Sdk.Beta.Be.Ai.Hosting;
using WoW.Two.Sdk.Beta.Be.Ai.Hosting.Access;
using WoW.Two.Sdk.Beta.Be.Ai.Module;

namespace Scfd.Api.Configurations;

/// <summary>Mounts the shared AI module's HTTP API (<c>api/ai/</c>: use cases, prompts, the inference log, eval sets, runs
/// and reports) on the internal source host whose shared AI is on (<see cref="SharedAiConfiguration.EnabledSetting"/>).</summary>
/// <remarks>
///   - the group needs a live SCFD operator (<see cref="AccessPolicies.Operator"/>), and every route keeps its own
///     <c>ai.*</c> scope (<see cref="AiApiPolicies"/>) as well: both must pass
///   - an SCFD operator holds every <c>ai.*</c> scope, as it holds every registry scope; a tenant caller (key, session or
///     service token) gets 403 even when its token lists an <c>ai.*</c> scope, and
///     <c>Ai:Api:AllowAnonymousInDevelopment</c> lifts only the route scopes, never the operator
///   - data scopes stay the AI package's default: the unscoped bucket, where the passes' calls and eval sets live
///   - the AI eval worker runs queued eval matrices beside the engine; <c>Scfd:Worker:Enabled=false</c> stops it too
/// </remarks>
internal static class AiApiConfiguration
{
    /// <summary>Holds the section of the AI eval worker's settings: poll interval, orphan threshold, concurrency.</summary>
    internal const string EvalWorkerSection = "Ai:EvalWorker";

    internal static void AddAiApiForOperators(this WebApplicationBuilder builder)
    {
        if (!SharedAiConfiguration.IsEnabled(builder.Configuration))
            return;

        builder.Services.AddAiApi().BindConfiguration(AiApiOptions.SectionName);
        builder.Services.AddScoped<IAuthorizationHandler, OperatorAiScopeHandler>();
        // Queued eval matrices (models x prompt versions) run here; Scfd:Worker:Enabled=false stops it with the engine.
        builder.Services.AddAiEvalWorker().BindConfiguration(EvalWorkerSection)
            .PostConfigure<IConfiguration>((options, configuration) => options.Enabled &= configuration.GetValue("Scfd:Worker:Enabled", true));
    }

    internal static void MapAiApiForOperators(this WebApplication app)
    {
        if (!SharedAiConfiguration.IsEnabled(app.Configuration))
            return;

        // Group and route policies are ANDed: the operator gate holds whatever ai.* scope a token lists.
        app.MapAiApi().RequireAuthorization(AccessPolicies.Operator);
    }

    /// <summary>Grants an <c>ai.*</c> scope to an SCFD operator: the operator key, an operator's console session or an
    /// operator service grant. It only lets an operator pass the route scopes; the group's operator policy is what keeps
    /// every other caller out.</summary>
    private sealed class OperatorAiScopeHandler(CallerResolver callers, IHttpContextAccessor contexts) : AuthorizationHandler<AiScopeRequirement>
    {
        protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, AiScopeRequirement requirement)
        {
            var cancellationToken = contexts.HttpContext?.RequestAborted ?? CancellationToken.None;
            if (context.User.Identity?.IsAuthenticated == true && await callers.ResolveAsync(context.User, cancellationToken) is { IsOperator: true })
                context.Succeed(requirement);
        }
    }
}
