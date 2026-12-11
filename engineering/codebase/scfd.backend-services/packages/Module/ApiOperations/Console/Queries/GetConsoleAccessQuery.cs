using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Console.Models;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Console.Queries;

/// <summary>Represents a query for the current caller's console sign-in mode and permissions.</summary>
internal sealed record GetConsoleAccessQuery(Caller? Caller) : IQuery<AppResult<ConsoleAccessModel>>;
