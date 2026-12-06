namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence.Entities;

/// <summary>Maps the key of a seeded row of <c>scfd.check_policies</c>; the policy itself is the engine's to read.</summary>
internal sealed class CheckPolicyEntity
{
    public const string TableName = "check_policies";

    public required Guid Id { get; set; }

    public required string Key { get; set; }
}
