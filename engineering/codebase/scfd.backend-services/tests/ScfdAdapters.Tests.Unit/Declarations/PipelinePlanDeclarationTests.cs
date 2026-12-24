using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Declarations;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.Declarations;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

namespace ScfdAdapters.Tests.Unit.Declarations;

public sealed class PipelinePlanDeclarationTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 27, 9, 0, 0, TimeSpan.Zero);

    public static TheoryData<PipelinePlanDeclaration, ContentPackageDeclaration> Plans => new()
    {
        { OlxPipelinePlan.Declaration, OlxContentPackage.Declaration },
        { AfishaPipelinePlan.Declaration, AfishaContentPackage.Declaration },
    };

    [Theory]
    [MemberData(nameof(Plans))]
    public void Declaration_ShouldPassThePlanRules_AgainstItsOwnPackage(PipelinePlanDeclaration plan, ContentPackageDeclaration package)
    {
        PipelinePlanRules.Validate([plan], [package], Now).Should().BeNull();
    }

    [Fact]
    public void Declarations_ShouldPassThePlanRules_TogetherInEitherOrder()
    {
        ContentPackageDeclaration[] packages = [OlxContentPackage.Declaration, AfishaContentPackage.Declaration];

        PipelinePlanRules.Validate([OlxPipelinePlan.Declaration, AfishaPipelinePlan.Declaration], packages, Now).Should().BeNull();
        PipelinePlanRules.Validate([AfishaPipelinePlan.Declaration, OlxPipelinePlan.Declaration], packages, Now).Should().BeNull();
    }

    [Fact]
    public void Declarations_ShouldNormalizeToEqualJson_InEitherOrder()
    {
        StoreJson.Write(PipelinePlanRules.Normalize([OlxPipelinePlan.Declaration, AfishaPipelinePlan.Declaration]))
            .Should().Be(StoreJson.Write(PipelinePlanRules.Normalize([AfishaPipelinePlan.Declaration, OlxPipelinePlan.Declaration])));
    }

    /// <summary>Checks that a stored target compares equal to the declared one after a read.</summary>
    [Theory]
    [MemberData(nameof(Plans))]
    public void Declaration_ShouldWriteEqualJson_AfterAStoreRoundTrip(PipelinePlanDeclaration plan, ContentPackageDeclaration package)
    {
        package.Should().NotBeNull();
        foreach (var target in PipelinePlanRules.Normalize([plan])[0].Targets)
        {
            string stored = StoreJson.Write(target);

            StoreJson.Write(StoreJson.Read(stored, target with { Key = "unread" })).Should().Be(stored);
        }
    }
}
