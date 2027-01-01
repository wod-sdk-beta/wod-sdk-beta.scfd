using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Reprocessing;

/// <summary>Holds the texts of the re-run and eval set errors.</summary>
internal static class ReprocessingErrorTexts
{
    /// <summary>Holds the text for a tag re-run in a host with tagging off.</summary>
    internal static readonly ErrorText TaggingOff = new("processing.tagging_off",
        "Tagging is off in this host: set {section}:Enabled before re-running post-tags.");

    /// <summary>Holds the text for an unknown re-run.</summary>
    internal static readonly ErrorText RerunNotFound = new("processing.rerun_not_found", "The re-run was not found.");

    /// <summary>Holds the text for a host without the shared AI eval bench.</summary>
    internal static readonly ErrorText EvalBenchMissing = new("processing.eval_bench_missing",
        "The shared AI eval bench is not composed in this host.");

    /// <summary>Holds the text for filling a set that evaluates another use case.</summary>
    internal static readonly ErrorText EvalSetOfAnotherUseCase = new("processing.eval_set_use_case",
        "The set evaluates {existing}, not {useCase}.");

    /// <summary>Holds the text for a malformed eval set key.</summary>
    internal static readonly ErrorText SetKeyMalformed = new("processing.eval_set_key_malformed",
        "A set key is lowercase letters, digits and hyphens.");

    /// <summary>Holds the text for a use case an eval set cannot take.</summary>
    internal static readonly ErrorText UseCaseUnknown = new("processing.use_case_unknown",
        "The use case is one of {UseCases}.");

    /// <summary>Holds the text for a sample size out of range.</summary>
    internal static readonly ErrorText SampleOutOfRange = new("processing.sample_out_of_range",
        "Sample {From} to {To} posts.");

    /// <summary>Holds the text for a list of more sources than one request takes.</summary>
    internal static readonly ErrorText TooManySources = new("processing.too_many_sources",
        "List at most {MaxCount} sources.");

    /// <summary>Holds the text for initial expected answers of an unknown kind.</summary>
    internal static readonly ErrorText ExpectedUnknown = new("processing.expected_unknown",
        "Expected answers start empty or current.");

    /// <summary>Holds the text for a re-run with no scope or more than one.</summary>
    internal static readonly ErrorText ScopeAmbiguous = new("processing.scope_ambiguous",
        "Name posts, list sources or pick all sources: exactly one scope.");

    /// <summary>Holds the text for a re-run naming more posts than one takes.</summary>
    internal static readonly ErrorText TooManyPosts = new("processing.too_many_posts",
        "Name at most {MaxCount} posts.");

    /// <summary>Holds the text for a re-run of an unknown use case.</summary>
    internal static readonly ErrorText UseCasesUnknown = new("processing.use_cases_unknown",
        "The use cases are {UseCases}.");

    /// <summary>Holds the text for a prompt version below one.</summary>
    internal static readonly ErrorText PromptVersionNotPositive = new("processing.prompt_version_not_positive",
        "The prompt version is positive.");
}
