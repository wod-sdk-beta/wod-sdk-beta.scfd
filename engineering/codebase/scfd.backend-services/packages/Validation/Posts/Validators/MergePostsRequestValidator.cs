using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Scfd.Posts.Validators;

/// <summary>Validates the merge of two posts.</summary>
internal sealed class MergePostsRequestValidator : AbstractValidator<MergePostsRequest>
{
    /// <summary>Creates the validator.</summary>
    public MergePostsRequestValidator()
    {
        RuleFor(request => request.LoserId)
            .Must((request, loser) => loser != request.SurvivorId)
            .WithText(PostErrorTexts.MergeSamePost);
    }
}
