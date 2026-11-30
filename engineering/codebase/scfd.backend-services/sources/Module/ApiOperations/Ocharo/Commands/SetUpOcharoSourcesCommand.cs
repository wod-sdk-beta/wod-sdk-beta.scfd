using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Module.ApiOperations.Ocharo.Models;
using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Ocharo;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.HarvestAdapters.Module.ApiOperations.Ocharo.Commands;

internal sealed record SetUpOcharoSourcesCommand(OcharoSetupRequest Request) : ICommand<AppResult<OcharoSetup>>;
