using Scfd.RealEstate.Api.Configurations;
using WoD.Sdk.Beta.Be.Meta;
using WoD.Sdk.Beta.Be.Observability.Logging;

namespace Scfd.RealEstate.Api;

/// <summary>Starts the independent real-estate search host.</summary>
public sealed class Program
{
    /// <summary>Starts the service with the supplied host arguments.</summary>
    public static Task<int> Main(string[] args)
    {
        ExceptionOutput.ReportCrashesWithoutMessages();

        return ServiceHost.RunAsync(args, builder => builder.Configure(), app => app.ConfigureAsync());
    }
}
