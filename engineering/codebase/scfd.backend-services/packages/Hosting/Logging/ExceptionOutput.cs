using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using WoD.Sdk.Beta.Be.Foundation.Logging;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Logging;

/// <summary>Keeps exception messages out of a host's outputs: its logs, its spans and its crash report.</summary>
/// <remarks>Described in <c>engineering/engineering.md</c> § Exceptions in outputs.</remarks>
public static class ExceptionOutput
{
    private static readonly Lazy<bool> Spans = new(ListenToSpans);
    private static readonly Lazy<bool> Crashes = new(ListenToCrashes);

    /// <summary>Reports an exception that ends the process as its type, frames and known refusal, not its message.</summary>
    /// <remarks>A host's <c>Main</c> calls it first, so a failed start is covered; the process then exits 1.</remarks>
    public static void ReportCrashesWithoutMessages() => _ = Crashes.Value;

    /// <summary>Wraps the logger factory the SDK registered and redacts what exceptions put on spans.</summary>
    internal static WebApplicationBuilder KeepExceptionMessagesOut(this WebApplicationBuilder builder)
    {
        _ = Spans.Value;
        var registered = builder.Services.Last(service => service.ServiceType == typeof(ILoggerFactory));
        builder.Services.Replace(ServiceDescriptor.Singleton<ILoggerFactory>(services =>
            new RedactingLoggerFactory((ILoggerFactory)Create(registered, services))));

        return builder;
    }

    private static object Create(ServiceDescriptor registered, IServiceProvider services) =>
        registered.ImplementationInstance
        ?? registered.ImplementationFactory?.Invoke(services)
        ?? ActivatorUtilities.CreateInstance(services, registered.ImplementationType!);

    /// <summary>Redacts every span, for the whole process.</summary>
    /// <remarks>Listening before a tracer provider does makes its exporters read the redacted span.</remarks>
    private static bool ListenToSpans()
    {
        ActivitySource.AddActivityListener(new ActivityListener
        {
            ShouldListenTo = static _ => true,
            // Recording an exception adds its message and its whole text unless the tags are already there.
            ExceptionRecorder = static (Activity _, Exception error, ref TagList tags) =>
            {
                tags.Add("exception.message", ExceptionNames.NameOf(error));
                tags.Add("exception.stacktrace", ExceptionText.Of(error));
            },
            // Instrumentation writes an exception's message as the status description.
            ActivityStopped = static activity =>
            {
                if (activity.Status == ActivityStatusCode.Error && activity.StatusDescription is not null)
                    activity.SetStatus(ActivityStatusCode.Error);
            },
        });

        return true;
    }

    private static bool ListenToCrashes()
    {
        AppDomain.CurrentDomain.UnhandledException += static (_, raised) =>
        {
            if (raised.ExceptionObject is not Exception error)
                return;

            System.Console.Error.WriteLine($"Unhandled exception. {ExceptionText.OfCrash(error)}");
            System.Console.Error.Flush();
            // The runtime prints the message after this handler returns, so the process ends here.
            if (raised.IsTerminating)
                Environment.Exit(1);
        };

        return true;
    }
}
