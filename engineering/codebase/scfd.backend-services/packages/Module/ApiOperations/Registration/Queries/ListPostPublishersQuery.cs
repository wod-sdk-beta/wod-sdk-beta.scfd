using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers.Models;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;

internal sealed record ListPostPublishersQuery(Caller? Caller) : IQuery<AppResult<IReadOnlyList<PostPublisherModel>>>;
