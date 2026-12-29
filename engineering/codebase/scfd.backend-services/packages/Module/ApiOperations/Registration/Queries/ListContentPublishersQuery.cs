using System.Globalization;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;

/// <summary>Lists the content publishers, described in one language.</summary>
/// <param name="Caller">The caller, when the request carries one.</param>
/// <param name="Culture">The reader's culture; none for English.</param>
internal sealed record ListContentPublishersQuery(Caller? Caller, CultureInfo? Culture) : IQuery<AppResult<IReadOnlyList<ContentPublisherDto>>>;
