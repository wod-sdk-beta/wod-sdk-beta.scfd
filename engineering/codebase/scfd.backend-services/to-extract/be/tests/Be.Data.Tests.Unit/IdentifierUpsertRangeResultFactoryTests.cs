namespace Be.Data.Tests.Unit;

/// <summary>Runs the factory checks over the identifier projection.</summary>
public sealed class IdentifierUpsertRangeResultFactoryTests : UpsertRangeResultFactoryTests<Guid>
{
    /// <inheritdoc />
    protected override Guid NewStored()
    {
        return Guid.NewGuid();
    }
}
