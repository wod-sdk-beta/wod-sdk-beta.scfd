using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Commands;

internal sealed record UnmergePostsCommand(Guid MergeId, Guid ContainerId) : ICommand<AppResult<PostMergeModel>>;
