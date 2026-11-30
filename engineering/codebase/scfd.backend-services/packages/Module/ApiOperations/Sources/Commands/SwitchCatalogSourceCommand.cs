using WoW.Two.Sdk.Beta.Be.Harvest.Sources;
using WoW.Two.Sdk.Beta.Be.Identity.ApiKeys;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Sources.Commands;

internal sealed record SwitchCatalogSourceCommand(
    string Key,
    bool TurnedOn,
    string ChangedBy) : ICommand<AppResult<CatalogSourceModel>>;
