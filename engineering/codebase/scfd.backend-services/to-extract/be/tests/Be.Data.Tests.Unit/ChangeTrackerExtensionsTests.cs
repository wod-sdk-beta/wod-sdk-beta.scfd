using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Data.EntityFrameworkCore.ChangeTracking;
using WoD.Sdk.Beta.Be.Foundation.Identifiers;

namespace Be.Data.Tests.Unit;

/// <summary>Checks what a write that bypasses change tracking refuses, over a context that never connects.</summary>
public sealed class ChangeTrackerExtensionsTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RequireNoPendingChanges_ShouldRefuseAnUnsavedChange(bool isAutoDetected)
    {
        using var context = new CrateContext();
        context.ChangeTracker.AutoDetectChangesEnabled = isAutoDetected;
        var crate = new CrateEntity { Id = 1, Key = "north" };
        context.Attach(crate);
        context.ChangeTracker.RequireNoPendingChanges();

        crate.Label = "tea";

        Assert.Throws<InvalidOperationException>(context.ChangeTracker.RequireNoPendingChanges);
    }

    [Fact]
    public void RequireUntracked_ShouldRefuseARowWhoseKeyIsTracked_UnderAnyId()
    {
        using var context = new CrateContext();
        context.Attach(new CrateEntity { Id = 1, Key = "north" });

        Assert.Throws<InvalidOperationException>(() => context.ChangeTracker.RequireUntracked<CrateEntity, string>(
            [new() { Id = 2, Key = "south" }, new() { Id = 3, Key = "north" }]));
    }

    [Fact]
    public void RequireUntracked_ShouldAcceptRows_WhenOnlyOtherKeysAreTracked()
    {
        using var context = new CrateContext();
        context.Attach(new CrateEntity { Id = 1, Key = "north" });

        context.ChangeTracker.RequireUntracked<CrateEntity, string>([new() { Id = 1, Key = "south" }]);
    }

    [Fact]
    public void ValidateUntracked_ShouldRefuseATrackedRow_AndLeaveItTracked()
    {
        using var context = new CrateContext();
        var crate = new CrateEntity { Id = 1, Key = "north" };
        context.Attach(crate);

        var error = context.ChangeTracker.ValidateUntracked(crate);

        var field = error!.Failures.Should().ContainSingle().Which;
        field.Property.Should().Be(nameof(crate.Id));
        field.Code.Should().Be("TrackedRow");
        field.Message.Should().Be("Supply a detached row.");
        context.Entry(crate).State.Should().Be(EntityState.Unchanged);
    }

    [Fact]
    public void ValidateUntracked_ShouldAcceptARowTheTrackerDoesNotTrack()
    {
        using var context = new CrateContext();

        context.ChangeTracker.ValidateUntracked(new CrateEntity { Id = 1, Key = "north" }).Should().BeNull();

        context.ChangeTracker.Entries().Should().BeEmpty();
    }

    private sealed class CrateContext : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder options)
        {
            options.UseNpgsql("Host=127.0.0.1;Port=1;Database=unused;Timeout=1");
        }

        protected override void OnModelCreating(ModelBuilder model)
        {
            model.Entity<CrateEntity>();
        }
    }

    private sealed class CrateEntity : IHasKey<string>
    {
        public int Id { get; init; }

        public required string Key { get; init; }

        public string Label { get; set; } = string.Empty;
    }
}
