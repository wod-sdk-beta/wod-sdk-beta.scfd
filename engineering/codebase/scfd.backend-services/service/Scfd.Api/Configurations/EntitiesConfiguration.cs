using Scfd.Infrastructure.Entities.Services;
using Scfd.Api.Entities;
using WoW.Two.Sdk.Beta.Be.Ai.Prompts;
using WoW.Two.Sdk.Beta.Be.Ai.Providers;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Entities;

namespace Scfd.Api.Configurations;

internal static class EntitiesConfiguration
{
    /// <summary>Composes the entity layer and its worker; <c>Harvest:Entities:Enabled</c> then lets a done extraction queue
    /// its post's resolution. A configured matching model can advise on ambiguous event identities.</summary>
    internal static void AddEntities(this WebApplicationBuilder builder)
    {
        builder.Services.AddScfdEntities().BindConfiguration(EntityConstants.SectionName).ValidateOnStart();
        builder.Services.AddScfdEntitiesWorker();
        if (SharedAiConfiguration.IsEnabled(builder.Configuration)
            && builder.Configuration["Harvest:Entities:MatchModel"] is { } route
            && SharedAiConfiguration.ParseRoute(route) is { } model)
            builder.Services.AddScoped<IEventMatchAdvisor>(services => new HaikuEventMatchAdvisor(
                services.GetRequiredService<IAiChatClients>(), services.GetRequiredService<IPromptsBroker>(), model,
                services.GetRequiredService<ILogger<HaikuEventMatchAdvisor>>()));
    }
}
