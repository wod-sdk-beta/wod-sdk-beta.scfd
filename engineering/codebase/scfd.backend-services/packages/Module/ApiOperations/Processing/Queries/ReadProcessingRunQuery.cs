using WoD.Sdk.Beta.Be.Scfd.Module.Reprocessing;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Processing.Queries;

internal sealed record ReadProcessingRunQuery(Guid RunId) : IQuery<AppResult<PostRerunStatusModel>>;
