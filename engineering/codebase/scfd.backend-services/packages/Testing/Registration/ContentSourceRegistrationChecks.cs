using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Eca.Testing.ContentSources;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

/// <summary>Checks the content source declarations a package ships against the declaration rules.</summary>
/// <remarks>Described in <c>packages/Module/Registration/registration.md</c>.</remarks>
public static class ContentSourceRegistrationChecks
{
    /// <summary>Names the rule that holds a declared specification to the content source rules.</summary>
    public const string ContentSourceSpecRule = "content-source-spec";

    /// <summary>Names the rule that keeps a declared source inside <c>robots.txt</c>.</summary>
    public const string RobotsIgnoreRule = "robots-ignore";

    /// <summary>Names the rule that keeps a declared capability policy well formed.</summary>
    public const string CapabilityPolicyRule = "capability-policy";

    /// <summary>Names the rule that keeps a declared model mode one of off, manual or auto.</summary>
    public const string ModelProcessingModeRule = "model-processing-mode";

    /// <summary>Checks every declaration a package ships.</summary>
    /// <param name="declarations">The package's content source declarations.</param>
    /// <returns>One failure per broken rule, each naming its source's key and the rule.</returns>
    public static IReadOnlyList<string> DeclarationsValid(IEnumerable<ContentSourceRegistration> declarations)
    {
        ArgumentNullException.ThrowIfNull(declarations);

        return [.. declarations.SelectMany(DeclarationValid)];
    }

    /// <summary>Checks one declaration: its specification, model mode, robots policy and capability policy.</summary>
    /// <param name="declaration">The content source declaration.</param>
    /// <returns>One failure per broken rule, naming the source's key and the rule; empty when it passes.</returns>
    public static IReadOnlyList<string> DeclarationValid(ContentSourceRegistration declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);

        var key = declaration.Spec?.Key.Value;
        List<string> failures = [.. ContentSourceSpecChecks.SpecValid(declaration.Spec!).Select(failure => Breaks(key, ContentSourceSpecRule, failure))];

        if (!Enum.IsDefined(declaration.ModelProcessingModeType))
            failures.Add(Breaks(key, ModelProcessingModeRule, "Model processing is off, manual or auto."));
        if (declaration.RobotsPolicyType != RobotsPolicyType.Obey)
            failures.Add(Breaks(key, RobotsIgnoreRule,
                $"A declared content source reads inside robots.txt, so its robots policy is {RobotsPolicyType.Obey}, not {declaration.RobotsPolicyType}."));
        if (declaration.CapabilityPolicy is { } policy)
            failures.AddRange(PolicyFailures(policy).Select(failure => Breaks(key, CapabilityPolicyRule, failure)));

        return failures;
    }

    private static string Breaks(
        string? sourceKey,
        string rule,
        string reason) =>
        $"The content source '{sourceKey}' breaks the declaration rule '{rule}': {reason}";

    private static IEnumerable<string> PolicyFailures(CapabilityPolicy policy)
    {
        if (policy.Defaults is { } defaults)
        {
            foreach (var failure in StepFailures("defaults", defaults.Lane, defaults.MaxUsdPerMonth))
                yield return failure;
        }

        foreach (var (stepKey, step) in policy.Steps)
        {
            if (!IsKey(stepKey))
                yield return $"The step key '{stepKey}' must match {StepConstants.KeyPattern}.";
            foreach (var failure in StepFailures(stepKey, step.Lane, step.MaxUsdPerMonth))
                yield return failure;
        }

        if (policy.MonthUsd is < 0)
            yield return "A monthly cap must not be negative.";
    }

    private static IEnumerable<string> StepFailures(
        string stepKey,
        string? lane,
        decimal? maxUsdPerMonth)
    {
        if (lane is not null && !IsKey(lane))
            yield return $"The lane of step '{stepKey}' must match {StepConstants.KeyPattern}.";
        if (maxUsdPerMonth is < 0)
            yield return $"The step '{stepKey}' has a negative monthly cap.";
    }

    private static bool IsKey(string value) => Regex.IsMatch(value, StepConstants.KeyPattern, RegexOptions.CultureInvariant);
}
