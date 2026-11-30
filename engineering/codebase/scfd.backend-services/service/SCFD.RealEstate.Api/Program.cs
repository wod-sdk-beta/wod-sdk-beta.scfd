using SCFD.RealEstate.Api.Configurations;
using WoW.Two.Sdk.Beta.Be.Meta;

namespace SCFD.RealEstate.Api;

/// <summary>Starts the independent real-estate search host.</summary>
public sealed class Program
{
    /// <summary>Starts the service with the supplied host arguments.</summary>
    public static Task<int> Main(string[] args) =>
        ServiceHost.RunAsync(args, builder => builder.Configure(), app => app.ConfigureAsync());
}
