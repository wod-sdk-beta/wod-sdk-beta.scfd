using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Data.Ranges;

namespace Be.Data.Tests.Unit;

/// <summary>Runs the factory checks over the entity projection, whose stored value can be null.</summary>
public sealed class EntityUpsertRangeResultFactoryTests : UpsertRangeResultFactoryTests<SampleEntity>
{
    /// <inheritdoc />
    protected override SampleEntity NewStored()
    {
        return new(Guid.NewGuid());
    }

    [Fact]
    public void Complete_ShouldRejectANullStoredValue()
    {
        var outcome = new UpsertOutcomeModel<SampleEntity> { ActionType = UpsertActionType.Inserted, StoredValue = null! };
        var call = () => UpsertRangeResultFactory.Complete<SampleEntity>(1, [(0, outcome)], []);

        call.Should().ThrowExactly<ArgumentNullException>().WithParameterName("outcomes");
    }
}
