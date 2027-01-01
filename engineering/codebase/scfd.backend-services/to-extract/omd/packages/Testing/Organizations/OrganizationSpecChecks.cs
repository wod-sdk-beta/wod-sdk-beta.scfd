using WoD.Sdk.Beta.Be.Foundation.Identifiers;
using WoD.Sdk.Beta.Be.Omd.Organizations.Constants;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Testing.Texts;

namespace WoD.Sdk.Beta.Be.Omd.Testing.Organizations;

/// <summary>Checks the organization specifications a package declares against the organization rules.</summary>
/// <remarks>Described in <c>packages/Testing/README.md</c>.</remarks>
public static class OrganizationSpecChecks
{
    /// <summary>Checks one declared specification.</summary>
    /// <param name="spec">The declared specification.</param>
    /// <returns>One failure per broken member, led by the member's name; empty when the specification passes.</returns>
    public static IReadOnlyList<string> SpecValid(OrganizationSpec spec)
    {
        if (spec is null)
            return ["Supply an organization specification."];

        string?[] failures =
        [
            Failure(nameof(OrganizationSpec.Key), StringKeys.IsValid<OrganizationKey>(spec.Key.Value) ? null : "Supply the organization key in lowercase snake_case."),
            Failure(nameof(OrganizationSpec.Name), TextChecks.FailureOf(spec.Name, "organization name", OrganizationConstants.MaxNameLength)),
        ];

        return [.. failures.OfType<string>()];
    }

    private static string? Failure(string member, string? message)
    {
        return message is null ? null : $"{member}: {message}";
    }
}
