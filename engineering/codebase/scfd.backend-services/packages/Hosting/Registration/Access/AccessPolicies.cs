namespace WoW.Two.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;

/// <summary>Holds the authorization policies beside the one-per-scope policies, which take the scope's name.</summary>
public static class AccessPolicies
{
    /// <summary>Holds the policy for an authenticated SCFD caller.</summary>
    public const string AnyCaller = "harvest:any-caller";

    /// <summary>Holds the policy for a live SCFD operator, whatever scopes it holds: the operator key, an operator's
    /// console session or an operator service grant; no tenant caller satisfies it.</summary>
    public const string Operator = "harvest:operator";

    /// <summary>Holds the policy for operators and sessions reading their own tenant.</summary>
    public const string TenantsRead = "harvest:tenants-read";

    /// <summary>Holds the operator policy for writing captures and reconciling stored posts.</summary>
    public const string ManageStorage = "harvest:manage-storage";

    /// <summary>Holds the operator policy for the console's source writes: publishers, names and reading pace.</summary>
    public const string ManagePostSources = "harvest:manage-sources";
}
