using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Holds the texts of a pipeline's rules: its scope, limits, steps and list of schedules.</summary>
public static class PipelineErrorTexts
{
    /// <summary>Holds the text for a path restriction with no path to stay under.</summary>
    public static readonly ErrorText ScopeUrlMissing = new("pipelines.scope_url_missing",
        "A path-restricted scope needs a starting URL.");

    /// <summary>Holds the text for a starting address that is no http(s) URL.</summary>
    public static readonly ErrorText ScopeUrlMalformed = new("pipelines.scope_url_malformed",
        "A pipeline's scope URL must be an absolute http(s) URL.");

    /// <summary>Holds the text for a scope parameter without a name.</summary>
    public static readonly ErrorText ScopeParameterUnnamed = new("pipelines.scope_parameter_unnamed",
        "A pipeline's scope parameter needs a name.");

    /// <summary>Holds the text for a scope parameter under the name of the address.</summary>
    public static readonly ErrorText ScopeParameterReserved = new("pipelines.scope_parameter_reserved",
        "A scope parameter cannot be named url; state the address as the scope's URL.");

    /// <summary>Holds the text for a scope parameter stated twice.</summary>
    public static readonly ErrorText ScopeParameterRepeated = new("pipelines.scope_parameter_repeated",
        "A pipeline's scope states the parameter '{Parameter}' twice.");

    /// <summary>Holds the text for a scope whose key is too long.</summary>
    public static readonly ErrorText ScopeTooLong = new("pipelines.scope_too_long",
        "A pipeline's scope must stay within {MaxLength} characters.");

    /// <summary>Holds the text for a page size outside its range.</summary>
    public static readonly ErrorText PageSizeOutOfRange = new("pipelines.page_size_out_of_range",
        "PageSize must be {From}–{To}.");

    /// <summary>Holds the text for a number of pages outside its range.</summary>
    public static readonly ErrorText MaxPagesOutOfRange = new("pipelines.max_pages_out_of_range",
        "MaxPages must be {From}–{To}.");

    /// <summary>Holds the text for a number of items outside its range.</summary>
    public static readonly ErrorText MaxItemsOutOfRange = new("pipelines.max_items_out_of_range",
        "MaxItems must be {From}–{To}.");

    /// <summary>Holds the text for a run budget of zero or less.</summary>
    public static readonly ErrorText RunBudgetNotPositive = new("pipelines.run_budget_not_positive",
        "Run budgets must be positive.");

    /// <summary>Holds the text for a malformed step key.</summary>
    public static readonly ErrorText StepKeyMalformed = new("pipelines.step_key_malformed",
        "The step key '{Step}' must match {Pattern}.");

    /// <summary>Holds the text for a malformed lane of a step.</summary>
    public static readonly ErrorText StepLaneMalformed = new("pipelines.step_lane_malformed",
        "The lane of step '{Step}' must match {Pattern}.");

    /// <summary>Holds the text for a step's monthly cap below zero.</summary>
    public static readonly ErrorText StepCapNegative = new("pipelines.step_cap_negative",
        "The step '{Step}' has a negative monthly cap.");

    /// <summary>Holds the text for a list that schedules capture beside a stage that does its work.</summary>
    public static readonly ErrorText SchedulePathsConflict = new("pipelines.schedule_paths_conflict",
        "A section runs either capture or the Post Preview Capture and Post FollowUp Capture stages.");

    /// <summary>Holds the text for limits set by a caller that is no operator.</summary>
    public static readonly ErrorText LimitsOperatorOnly = new("pipelines.limits_operator_only",
        "Only the operator sets a pipeline's limits.");

    /// <summary>Holds the text for a stage's pace set by a caller that is no operator.</summary>
    public static readonly ErrorText PacingOperatorOnly = new("pipelines.pacing_operator_only",
        "Only an operator sets a stage's request gap and parallel fetches; they pace a host every tenant shares.");

    /// <summary>Holds the text for a port named by a caller that is no operator.</summary>
    public static readonly ErrorText PortOperatorOnly = new("pipelines.port_operator_only",
        "Only an operator names a port other than the scheme's default in a pipeline's scope URL.");

    /// <summary>Holds the text for a discovery status that does not exist.</summary>
    public static readonly ErrorText DiscoveryStatusUnknown = new("discoveries.status_unknown",
        "Use a known discovery status.");
}
