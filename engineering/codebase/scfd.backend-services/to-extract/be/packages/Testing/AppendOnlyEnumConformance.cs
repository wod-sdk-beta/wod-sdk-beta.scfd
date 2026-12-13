using WoD.Sdk.Beta.Be.Foundation.Enums;
using Xunit;

namespace WoD.Sdk.Beta.Be.Testing.Enums;

/// <summary>Provides the conformance suite every append-only enum's tests inherit.</summary>
/// <typeparam name="TEnum">The append-only enum.</typeparam>
/// <remarks>Described in <c>to-extract/be/packages/Testing.ToExtract/README.md</c>.</remarks>
public abstract class AppendOnlyEnumConformance<TEnum>
    where TEnum : struct, Enum
{
    private const string RetireHint =
        "Never remove or rename a member: retire it instead with [Retired] when nothing replaces it, "
        + "or [RetiredBy(successor)] when another member does.";

    /// <summary>Gets the members snapshot file, relative to the test output directory.</summary>
    protected abstract string SnapshotPath { get; }

    /// <summary>The enum carries <see cref="AppendOnlyAttribute"/>.</summary>
    [Fact]
    public void Enum_ShouldBeMarkedAppendOnly()
    {
        if (!typeof(TEnum).IsDefined(typeof(AppendOnlyAttribute), inherit: false))
        {
            Assert.Fail(
                $"Mark {typeof(TEnum).Name} [AppendOnly]: its tests check it as an append-only enum, whose members are only added or "
                + "retired, never renamed or removed.");
        }
    }

    /// <summary>Every name the snapshot lists is still a member of the enum: a removal or a rename fails.</summary>
    [Fact]
    public void Snapshot_ShouldListOnlyCurrentMembers()
    {
        var result = AppendOnlyEnumSnapshot<TEnum>.CompareFile(SnapshotPath);

        if (result.Removed.Count > 0)
            Assert.Fail(FailureMessage(result));
    }

    /// <summary>Every member of the enum is listed once: the failure prints the lines to append.</summary>
    [Fact]
    public void Snapshot_ShouldListEveryMemberOnce()
    {
        var result = AppendOnlyEnumSnapshot<TEnum>.CompareFile(SnapshotPath);

        if (result.Unlisted.Count > 0 || result.Duplicates.Count > 0)
            Assert.Fail(FailureMessage(result));
    }

    /// <summary>Every member keeps the value the snapshot lists for it: a changed value fails.</summary>
    [Fact]
    public void Snapshot_ShouldKeepEveryMembersValue()
    {
        var result = AppendOnlyEnumSnapshot<TEnum>.CompareFile(SnapshotPath);

        if (result.Changed.Count > 0)
            Assert.Fail(FailureMessage(result));
    }

    /// <summary>No member carries both <see cref="RetiredAttribute"/> and <see cref="RetiredByAttribute"/>.</summary>
    [Fact]
    public void Retirements_ShouldRetireAMemberOnce()
    {
        EnumCheck.Holds("RetiredOnce", EnumRetirementChecks.RetiredOnce<TEnum>());
    }

    /// <summary>Every successor is a defined member other than the member itself, on a chain that does not loop.</summary>
    [Fact]
    public void Retirements_ShouldNameValidSuccessors()
    {
        EnumCheck.Holds("SuccessorValid", EnumRetirementChecks.SuccessorsValid<TEnum>());
    }

    private string FailureMessage(AppendOnlyEnumSnapshotResult result)
    {
        return $"Snapshot file: {SnapshotPath}{Environment.NewLine}{result.FailureMessage(RetireHint)}";
    }
}
