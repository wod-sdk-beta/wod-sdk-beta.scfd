using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Reprocessing;

/// <summary>Holds the names and limits operator re-runs and eval sets share with hosts.</summary>
public static class PostReprocessingConstants
{
    /// <summary>The scope of a run over named posts.</summary>
    public const string PostsScope = "posts";

    /// <summary>The scope of a run over listed sources.</summary>
    public const string ContentSourcesScope = "sources";

    /// <summary>The scope of a run over every source.</summary>
    public const string AllScope = "all";

    /// <summary>Holds the maximum number of posts a re-run can name.</summary>
    public const int MaxPosts = 1000;

    /// <summary>Holds the maximum number of sources a re-run or eval set request can list.</summary>
    public const int MaxContentSources = 100;

    /// <summary>Holds the maximum number of posts an eval set request can sample.</summary>
    public const int MaxSample = 500;

    /// <summary>Holds the maximum number of use cases a re-run can list, repeats included.</summary>
    public const int MaxUseCases = 100;

    /// <summary>Holds the maximum length of an eval set's key.</summary>
    public const int MaxSetKeyLength = 64;

    /// <summary>Holds the maximum trimmed length of who asked for a re-run.</summary>
    public const int MaxRequestedByLength = 100;

    /// <summary>Holds the maximum number of answer fields a new eval set scores.</summary>
    public const int MaxScoreFields = 100;

    /// <summary>Holds the maximum length of one scored answer field.</summary>
    public const int MaxScoreFieldLength = 200;

    /// <summary>Holds the maximum trimmed length of a new eval set's note.</summary>
    public const int MaxNoteLength = 2000;

    /// <summary>Expected answers start as an empty object.</summary>
    public const string ExpectedEmpty = "empty";

    /// <summary>Expected answers start as the post's current done answer.</summary>
    public const string ExpectedCurrent = "current";

    /// <summary>The tag every item an eval set call adds carries until someone reviews its expected answer.</summary>
    public const string UnreviewedTag = "unreviewed";

    /// <summary>Who an expected answer taken from the current done answer is labelled by.</summary>
    public const string CurrentAnswerLabel = "scfd:current-answer";

    /// <summary>Gets the use cases a run may name, tagging first.</summary>
    public static IReadOnlyList<string> UseCases { get; } =
        [PostTagsConstants.UseCase, PostExtractionConstants.EventUseCase, PostExtractionConstants.ListingUseCase];
}
