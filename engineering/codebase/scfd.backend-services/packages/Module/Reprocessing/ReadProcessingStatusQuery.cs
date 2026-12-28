using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Reprocessing;

internal sealed record ReadProcessingStatusQuery : IQuery<AppResult<PostProcessingStatusModel>>;
