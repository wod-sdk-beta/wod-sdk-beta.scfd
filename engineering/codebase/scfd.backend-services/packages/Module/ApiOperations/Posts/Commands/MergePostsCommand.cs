using WoW.Two.Sdk.Beta.Be.Harvest.Posts;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Posts.Commands;

internal sealed record MergePostsCommand(
    Guid ContainerId,
    Guid SurvivorId,
    Guid LoserId) : ICommand<AppResult<PostMergeModel>>;
