using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Console.Models;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Console.Queries;

/// <summary>Reads the console sign-in mode and permissions for the current browser session.</summary>
internal sealed record GetConsoleAccessQuery(Caller? Caller) : IQuery<AppResult<ConsoleAccessModel>>;
