using Microsoft.AspNetCore.Authorization;
using WoD.Sdk.Beta.Be.Realtime.SignalR;
using WoD.Sdk.Beta.Be.Scfd.Tenants;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Realtime;

/// <summary>Pushes run changes to every console that may read runs; clients call nothing and read REST after each hint.</summary>
/// <remarks>Described in <c>engineering/codebase/scfd.backend-services/packages/Module/Engine/engine.md</c> § Run feed.</remarks>
[Authorize(Policy = ScfdScopeConstants.PipelinesRead)]
public sealed class ScfdHub : SdkHub<IScfdHubClient>;
