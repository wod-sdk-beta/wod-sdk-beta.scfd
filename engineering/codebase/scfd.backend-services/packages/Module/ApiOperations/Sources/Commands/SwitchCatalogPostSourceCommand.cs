using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Identity.ApiKeys;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Sources.Commands;

internal sealed record SwitchCatalogPostSourceCommand(
    string Key,
    bool IsTurnedOn,
    string UpdatedBy) : ICommand<AppResult<CatalogPostSourceModel>>;
