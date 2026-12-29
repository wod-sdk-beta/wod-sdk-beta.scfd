using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Commands;

internal sealed record MergePostsCommand(MergePostsRequest Request) : ICommand<AppResult<PostMergeModel>>;
