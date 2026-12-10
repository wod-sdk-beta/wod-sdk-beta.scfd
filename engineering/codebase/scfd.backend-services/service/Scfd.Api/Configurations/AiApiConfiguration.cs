using WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using WoW.Two.Sdk.Beta.Be.Ai.Hosting;
using WoW.Two.Sdk.Beta.Be.Ai.Hosting.Access;
using WoW.Two.Sdk.Beta.Be.Ai.Module;

namespace Scfd.Api.Configurations;

/// <summary>Mounts the shared AI module's HTTP API (<c>api/ai/</c>) on the internal host with shared AI on.</summary>
/// <remarks>Described in <c>engineering/development/ai-operations.md</c> § Evals from stored posts.</remarks>
internal static class AiApiConfiguration
{
    /// <summary>Holds the section of the AI eval worker's settings.</summary>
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

    /// <summary>Grants an <c>ai.*</c> scope to an SCFD operator: its key, console session or service grant.</summary>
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
