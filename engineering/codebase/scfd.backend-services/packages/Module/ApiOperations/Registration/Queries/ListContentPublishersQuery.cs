using WoD.Sdk.Beta.Be.Scfd.ContentPublishers;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;

internal sealed record ListContentPublishersQuery(Caller? Caller) : IQuery<AppResult<IReadOnlyList<ContentPublisherModel>>>;
