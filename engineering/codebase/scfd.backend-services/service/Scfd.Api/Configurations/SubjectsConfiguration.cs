using Scfd.Infrastructure.Subjects.Services;
using Scfd.Api.Subjects;
using WoW.Two.Sdk.Beta.Be.Ai.Prompts;
using WoW.Two.Sdk.Beta.Be.Ai.Providers;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Subjects;

namespace Scfd.Api.Configurations;

internal static class SubjectsConfiguration
{
    /// <summary>Composes the subject layer and its worker; <c>Scfd:Subjects:Enabled</c> then lets a done extraction queue
    /// its post's resolution. A configured matching model can advise on ambiguous event identities.</summary>
    internal static void AddSubjects(this WebApplicationBuilder builder)
    {
        builder.Services.AddScfdSubjects().BindConfiguration(SubjectConstants.SectionName).ValidateOnStart();
        builder.Services.AddScfdSubjectsWorker();
        if (SharedAiConfiguration.IsEnabled(builder.Configuration)
            && builder.Configuration["Scfd:Subjects:MatchModel"] is { } route
            && SharedAiConfiguration.ParseRoute(route) is { } model)
            builder.Services.AddScoped<IEventMatchAdvisor>(services => new HaikuEventMatchAdvisor(
                services.GetRequiredService<IAiChatClients>(), services.GetRequiredService<IPromptsBroker>(), model,
                services.GetRequiredService<ILogger<HaikuEventMatchAdvisor>>()));
    }
}
