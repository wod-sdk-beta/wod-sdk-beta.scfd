using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Commands;
using WoD.Sdk.Beta.Be.Scfd.Posts;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Posts.Validators;

/// <summary>Validates the command that merges two posts, before its handler.</summary>
internal sealed class MergePostsCommandValidator : AbstractValidator<MergePostsCommand>
{
    /// <summary>Creates the validator.</summary>
    /// <param name="request">The validator of the command's body.</param>
    public MergePostsCommandValidator(FluentValidation.IValidator<MergePostsRequest> request)
    {
        this.RuleForPayload(command => command.Request, request);
    }
}
