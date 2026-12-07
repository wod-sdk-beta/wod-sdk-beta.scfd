using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Models;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Commands;

internal sealed record SetUpOcharoPostSourcesCommand(OcharoSetupRequest Request) : ICommand<AppResult<OcharoSetup>>;
