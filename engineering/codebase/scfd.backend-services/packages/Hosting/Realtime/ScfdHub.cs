using Microsoft.AspNetCore.Authorization;
using WoD.Sdk.Beta.Be.Realtime.SignalR;
using WoD.Sdk.Beta.Be.Scfd.Tenants;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Realtime;

/// <summary>Pushes run changes to every console that may read runs.</summary>
/// <remarks>Described in <c>packages/Module/Engine/engine.md</c> § Run feed.</remarks>
[Authorize(Policy = ScfdScopeConstants.PipelinesRead)]
public sealed class ScfdHub : SdkHub<IScfdHubClient>;
