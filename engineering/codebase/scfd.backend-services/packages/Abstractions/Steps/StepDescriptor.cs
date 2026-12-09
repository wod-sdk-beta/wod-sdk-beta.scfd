namespace WoW.Two.Sdk.Beta.Be.Scfd.Steps;

/// <summary>Represents an adapter's step declaration.</summary>
public sealed record StepDescriptor
{
    /// <summary>Gets the step's key within its adapter.</summary>
    public required string Key { get; init; }

    /// <summary>Gets what the step does.</summary>
    public required StepRoleType RoleType { get; init; }

    /// <summary>Gets what the step needs to read its content.</summary>
    public StepRequirements Requires { get; init; } = new();

    /// <summary>Gets the lane the step runs in.</summary>
    public string Lane { get; init; } = StepConstants.DefaultLane;

    /// <summary>Gets whether the step is optional.</summary>
    public bool IsOptional { get; init; }
}
