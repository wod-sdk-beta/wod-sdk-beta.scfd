using System.Text.RegularExpressions;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using Xunit;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Steps;

/// <summary>Specifies what the engine assumes of one <see cref="ISourceAdapter"/> and the <see cref="IStepBroker"/>s serving its steps.</summary>
/// <remarks>
/// Each case mirrors a rule the engine enforces at run time (<c>RunPlanner</c>, <c>WorkExecutor</c>, <c>PostSourceAddress</c>) or guards
/// against one registration silently shadowing another (one broker per declared step). The suite touches no network and no store.
/// A subclass that must skip a case overrides it with <c>[Fact(Skip = "reason")]</c>.
/// </remarks>
public abstract class SourceAdapterConformance
{
    private static readonly Regex StepKeyPattern = new(StepConstants.KeyPattern, RegexOptions.CultureInvariant);

    /// <summary>Gets the adapter under test.</summary>
    protected abstract ISourceAdapter Adapter { get; }

    /// <summary>Gets every step broker the host registers, whatever adapter each belongs to.</summary>
    protected abstract IReadOnlyList<IStepBroker> Brokers { get; }

    /// <summary>Gets one or more registered sources the adapter serves.</summary>
    protected abstract IReadOnlyList<PostSourceModel> Samples { get; }

    /// <summary>Gets every adapter the host registers, in registration order; the adapter under test alone unless overridden.</summary>
    protected virtual IReadOnlyList<ISourceAdapter> RegisteredAdapters => [Adapter];

    /// <summary>The suite holds at least one sample, so no case passes by looping over nothing.</summary>
    [Fact]
    public virtual void Samples_ShouldNotBeEmpty() => Samples.Should().NotBeEmpty();

    /// <summary>The adapter serves each sample, as the registry's selection requires of the adapter it picks.</summary>
    [Fact]
    public virtual void CanServe_ShouldBeTrue_ForEachSample()
    {
        foreach (PostSourceModel sample in Samples)
            Adapter.CanServe(sample).Should().BeTrue($"'{sample.Url}' is a sample the adapter '{Adapter.Key}' serves");
    }

    /// <summary>The engine picks the last registered adapter that serves a source, so a later one must not shadow this adapter.</summary>
    [Fact]
    public virtual void CanServe_ShouldMakeTheAdapterTheOneTheEngineSelects_ForEachSample()
    {
        foreach (PostSourceModel sample in Samples)
        {
            ISourceAdapter? selected = RegisteredAdapters.LastOrDefault(candidate => candidate.CanServe(sample));

            selected.Should().BeSameAs(Adapter, $"the engine runs '{sample.Url}' with the last adapter that serves it");
        }
    }

    /// <summary>A step key and a step lane match the key pattern, and no two steps share a key.</summary>
    [Fact]
    public virtual void Describe_ShouldDeclareUniqueStepKeysThatMatchThePattern()
    {
        foreach (AdapterDescriptor descriptor in Describe())
        {
            string[] keys = [.. descriptor.Steps.Select(step => step.Key)];

            keys.Should().OnlyContain(key => key != null && StepKeyPattern.IsMatch(key), $"each step key matches {StepConstants.KeyPattern}");
            keys.Should().OnlyHaveUniqueItems("the engine resolves a step by its key with SingleOrDefault");
            descriptor.Steps.Select(step => step.Lane).Should().OnlyContain(lane => lane != null && StepKeyPattern.IsMatch(lane),
                $"each lane matches {StepConstants.KeyPattern}");
        }
    }

    /// <summary>Each plan is keyed by a defined work kind, which a run can start.</summary>
    [Fact]
    public virtual void Describe_ShouldPlanOnlyDefinedWorkTypes()
    {
        foreach (AdapterDescriptor descriptor in Describe())
            descriptor.Plans.Keys.Should().OnlyContain(kind => Enum.IsDefined(kind), "a run starts only a defined work kind");
    }

    /// <summary>A plan names only steps the descriptor declares, or the engine skips the step it cannot find.</summary>
    [Fact]
    public virtual void Describe_ShouldPlanOnlyDeclaredSteps()
    {
        foreach (AdapterDescriptor descriptor in Describe())
        {
            HashSet<string> declared = [.. descriptor.Steps.Select(step => step.Key)];

            foreach ((WorkType kind, IReadOnlyList<string> plan) in descriptor.Plans)
                plan.Should().OnlyContain(key => declared.Contains(key), $"the '{kind}' plan names only declared steps");
        }
    }

    /// <summary>A Post Preview Capture plan the adapter offers names an Enumerate step, as the engine starts that run from one.</summary>
    [Fact]
    public virtual void Describe_ShouldGiveAPostPreviewCapturePlanAnEnumerateStep()
    {
        foreach (AdapterDescriptor descriptor in Describe())
        {
            if (!descriptor.Plans.TryGetValue(WorkType.PostPreviewCapture, out IReadOnlyList<string>? plan) || plan.Count == 0)
                continue;

            plan.Any(key => descriptor.Steps.Any(step => step.Key == key && step.RoleType == StepRoleType.Enumerate)).Should().BeTrue(
                "the engine keeps only the Enumerate steps of a Post Preview Capture plan, so one with none is offered but cannot run");
        }
    }

    /// <summary>A Post Follow-Up Capture plan the adapter offers has a non-optional Detail step, as the engine runs that work through one.</summary>
    [Fact]
    public virtual void Describe_ShouldGiveAPostFollowUpCapturePlanARequiredDetailStep()
    {
        foreach (AdapterDescriptor descriptor in Describe())
        {
            if (!descriptor.Plans.TryGetValue(WorkType.PostFollowUpCapture, out IReadOnlyList<string>? plan) || plan.Count == 0)
                continue;

            descriptor.Steps.Any(step => step.RoleType == StepRoleType.Detail && !step.IsOptional).Should().BeTrue(
                "the engine runs Post Follow-Up Capture through the first non-optional Detail step, so a plan with none is offered but cannot run");
        }
    }

    /// <summary>The descriptor's source address and host key give a request origin, as <c>PostSourceAddress</c> requires before a run starts.</summary>
    [Fact]
    public virtual void Describe_ShouldDeclareAValidSourceAddress_ForEachSample()
    {
        foreach (PostSourceModel sample in Samples)
            AddressError(sample, Adapter.Describe(sample)).Should().BeNull(
                $"the engine refuses a run of '{sample.Url}' whose adapter address is invalid");
    }

    /// <summary>
    /// Each declared step has exactly one broker for the adapter's key and the step's key. None leaves the run unavailable;
    /// several silently shadow each other, because the engine runs the last one registered (<c>WorkExecutor</c>).
    /// </summary>
    [Fact]
    public virtual void Brokers_ShouldServeEachDeclaredStepExactlyOnce_SoNoneIsSilentlyShadowed()
    {
        foreach (AdapterDescriptor descriptor in Describe())
        {
            foreach (StepDescriptor step in descriptor.Steps)
            {
                int served = Brokers.Count(broker => broker.AdapterKey == Adapter.Key && broker.StepKey == step.Key);

                served.Should().Be(1, $"the step '{step.Key}' of '{Adapter.Key}' needs exactly one broker; none leaves the run unavailable, several leave the last to win");
            }
        }
    }

    /// <summary>
    /// The engine freezes one description and later readers describe the source again, so two calls agree on every field the engine
    /// re-reads: each step's key, role, optionality, lane and requirements, the source address, the host key and the plans.
    /// </summary>
    [Fact]
    public virtual void Describe_ShouldAnswerTheSameDeclaration_OnEachCall()
    {
        foreach (PostSourceModel sample in Samples)
        {
            AdapterDescriptor first = Adapter.Describe(sample);
            AdapterDescriptor second = Adapter.Describe(sample);

            second.Steps.Select(StepShape.Of).Should().Equal(first.Steps.Select(StepShape.Of), "the steps are the same on each call");
            second.SourceUrl.Should().Be(first.SourceUrl, "the source address is the same on each call");
            second.HostKey.Should().Be(first.HostKey, "the host key is the same on each call");
            second.Plans.Keys.OrderBy(kind => kind).Should().Equal(first.Plans.Keys.OrderBy(kind => kind), "the planned work kinds are the same on each call");

            foreach ((WorkType kind, IReadOnlyList<string> plan) in first.Plans)
                second.Plans[kind].Should().Equal(plan, $"the '{kind}' plan is the same on each call");
        }
    }

    /// <summary>Describes each sample once.</summary>
    private List<AdapterDescriptor> Describe() => [.. Samples.Select(Adapter.Describe)];

    /// <summary>Mirrors <c>PostSourceAddress.Resolve</c>: names why the descriptor's address gives no request origin, or null when it does.</summary>
    private static string? AddressError(PostSourceModel source, AdapterDescriptor descriptor)
    {
        Uri? origin = null;

        if (descriptor.SourceUrl is { } declared)
        {
            if (declared != declared.Trim())
                return $"the SourceUrl '{declared}' has leading or trailing whitespace";
            if (!Uri.TryCreate(declared, UriKind.Absolute, out origin))
                return $"the SourceUrl '{declared}' is not an absolute address";
            if (origin.Scheme is not ("http" or "https"))
                return $"the SourceUrl '{declared}' is not http or https";
            if (origin.UserInfo.Length != 0)
                return $"the SourceUrl '{declared}' carries credentials";
            if (origin.Host.Length == 0)
                return $"the SourceUrl '{declared}' has no host";
            if (origin.Query.Length != 0 || origin.Fragment.Length != 0)
                return $"the SourceUrl '{declared}' carries a query or a fragment";
        }

        string? host = origin?.IdnHost ?? source.Url?.IdnHost;

        if (string.IsNullOrEmpty(host))
            return "neither the SourceUrl nor the source has a host";

        return descriptor.HostKey is { } key && !string.Equals(key, host, StringComparison.OrdinalIgnoreCase)
            ? $"the HostKey '{key}' differs from the host '{host}'"
            : null;
    }

    /// <summary>Holds the fields of a step the engine re-reads, so two descriptions compare field by field.</summary>
    private sealed record StepShape(string Key, StepRoleType RoleType, bool IsOptional, string Lane, StepRequirements Requires)
    {
        internal static StepShape Of(StepDescriptor step) => new(step.Key, step.RoleType, step.IsOptional, step.Lane, step.Requires);
    }
}
