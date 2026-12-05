using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Identity.ApiKeys;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Sources.Commands;

internal sealed record SwitchCatalogPostSourceCommand(
    string Key,
    bool IsTurnedOn,
    string UpdatedBy) : ICommand<AppResult<CatalogPostSourceModel>>;
