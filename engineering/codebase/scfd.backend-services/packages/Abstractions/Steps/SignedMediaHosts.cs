using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Steps;

/// <summary>Names a platform's hosts whose media addresses carry a signature that changes between readings.</summary>
/// <remarks>The duplicate check compares such addresses by path alone; a source's package registers its hosts.</remarks>
/// <param name="PlatformInstanceType">The platform whose posts' images are copied from these hosts alone.</param>
/// <param name="Suffixes">The host endings, each with its leading dot.</param>
public sealed record SignedMediaHosts(PlatformInstanceType PlatformInstanceType, IReadOnlyList<string> Suffixes);
