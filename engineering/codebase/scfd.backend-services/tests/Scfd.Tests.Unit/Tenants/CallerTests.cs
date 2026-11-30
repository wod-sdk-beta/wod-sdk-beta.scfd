using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Containers;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Sources.Fetching;

namespace Scfd.Tests.Unit.Tenants;

/// <summary>Who reads a source: the operator any, a tenant its own containers' and the pool's shareable ones.</summary>
public sealed class CallerTests
{
    [Fact]
    public void CanRead_ShouldShowATenantOnlyThePoolsShareableSources()
    {
        var pool = Container(ContainerKind.Pool, null);
        var tenant = new Caller(false, Guid.NewGuid());
        var @operator = new Caller(true, null);
        var shareable = Source(pool, shareable: true);
        var restricted = Source(pool, shareable: false);

        tenant.CanRead(pool, shareable).Should().BeTrue();
        tenant.CanRead(pool, restricted).Should().BeFalse();
        @operator.CanRead(pool, restricted).Should().BeTrue();
    }

    [Fact]
    public void CanRead_ShouldIgnoreTheFlagInPrivateContainers_AndKeepTheContainerRule()
    {
        var tenant = new Caller(false, Guid.NewGuid());
        var own = Container(ContainerKind.Private, tenant.TenantId);
        var foreign = Container(ContainerKind.Private, Guid.NewGuid());

        tenant.CanRead(own, Source(own, shareable: false)).Should().BeTrue();
        tenant.CanRead(foreign, Source(foreign, shareable: true)).Should().BeFalse();
    }

    [Fact]
    public void CanRead_ShouldRefuseASourceOutsideTheContainer()
    {
        var @operator = new Caller(true, null);
        var first = Container(ContainerKind.Private, Guid.NewGuid());
        var second = Container(ContainerKind.Private, Guid.NewGuid());

        @operator.CanRead(first, Source(second, shareable: true)).Should().BeFalse();
    }

    private static ContainerModel Container(ContainerKind kind, Guid? tenantId) => new()
    {
        Id = Guid.NewGuid(), Kind = kind, TenantId = tenantId, EmbeddingsEnabled = false, State = ContainerState.Active,
        CreatedAtUtc = DateTimeOffset.UnixEpoch,
    };

    private static SourceModel Source(ContainerModel container, bool shareable) => new()
    {
        Id = Guid.NewGuid(), ContainerId = container.Id, Family = SourceFamily.Site, Handle = "example.test",
        Coverage = SourceCoverage.Whole, Completeness = SourceCompleteness.Complete, Posture = SourcePosture.OwnFetch,
        Permission = SourcePermission.Open, PoolShareable = shareable, RobotsPolicy = RobotsPolicy.Obey, ConsentBasis = ConsentBasis.None,
        Authority = SourceConstants.DefaultAuthority, RetentionClass = SourceConstants.StandardRetentionClass, CapabilityPolicy = new(),
        State = SourceState.Active, StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
    };
}
