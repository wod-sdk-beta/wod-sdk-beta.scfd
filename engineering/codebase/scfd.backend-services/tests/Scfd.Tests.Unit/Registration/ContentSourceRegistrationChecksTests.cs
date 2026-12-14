using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

namespace Scfd.Tests.Unit.Registration;

public sealed class ContentSourceRegistrationChecksTests
{
    [Fact]
    public void DeclarationValid_ShouldPass_WhenRobotsAreObeyedAndThePolicyIsWellFormed()
    {
        ContentSourceRegistrationChecks.DeclarationValid(Declared()).Should().BeEmpty();
        ContentSourceRegistrationChecks.DeclarationValid(Declared() with
        {
            CapabilityPolicy = new CapabilityPolicy
            {
                Defaults = new StepCapabilityPolicy { MaxUsdPerMonth = 10 },
                Steps = new Dictionary<string, StepCapabilityPolicy> { ["contact"] = new() { Lane = "contact", MaxUsdPerMonth = 3 } },
                MonthUsd = 30,
            },
        }).Should().BeEmpty();
    }

    [Fact]
    public void DeclarationValid_ShouldNameTheSourceAndTheRobotsIgnoreRule_WhenTheDeclarationIgnoresRobots()
    {
        ContentSourceRegistrationChecks.DeclarationValid(Declared() with { RobotsPolicyType = RobotsPolicyType.Ignore })
            .Should().ContainSingle().Which.Should().Contain("The content source 'olx_uz_source'").And.Contain("'robots-ignore'")
            .And.Contain("A declared content source reads inside robots.txt");
    }

    [Theory]
    [InlineData(ModelProcessingModeType.Off)]
    [InlineData(ModelProcessingModeType.Manual)]
    [InlineData(ModelProcessingModeType.Auto)]
    public void DeclarationValid_ShouldPass_WhenTheModelModeIsDefined(ModelProcessingModeType mode)
    {
        ContentSourceRegistrationChecks.DeclarationValid(Declared() with { ModelProcessingModeType = mode }).Should().BeEmpty();
    }

    [Fact]
    public void DeclarationValid_ShouldNameTheSourceAndTheModelProcessingModeRule_WhenTheModelModeIsUndefined()
    {
        ContentSourceRegistrationChecks.DeclarationValid(Declared() with { ModelProcessingModeType = (ModelProcessingModeType)99 })
            .Should().ContainSingle().Which.Should().Contain("'olx_uz_source'").And.Contain("'model-processing-mode'")
            .And.Contain("Model processing is off, manual or auto.");
    }

    [Theory]
    [InlineData("month")]
    [InlineData("defaults")]
    [InlineData("lane")]
    [InlineData("key")]
    public void DeclarationValid_ShouldNameTheSourceAndTheCapabilityPolicyRule_WhenThePolicyIsMalformed(string broken)
    {
        var policy = broken switch
        {
            "month" => new CapabilityPolicy { MonthUsd = -1 },
            "defaults" => new CapabilityPolicy { Defaults = new StepCapabilityPolicy { MaxUsdPerMonth = -1 } },
            "lane" => new CapabilityPolicy { Steps = new Dictionary<string, StepCapabilityPolicy> { ["detail"] = new() { Lane = "Lane One" } } },
            _ => new CapabilityPolicy { Steps = new Dictionary<string, StepCapabilityPolicy> { ["has_underscore"] = new() } },
        };

        ContentSourceRegistrationChecks.DeclarationValid(Declared() with { CapabilityPolicy = policy })
            .Should().ContainSingle().Which.Should().Contain("'olx_uz_source'").And.Contain("'capability-policy'");
    }

    [Fact]
    public void DeclarationValid_ShouldNameTheContentSourceSpecRule_WhenTheSpecificationIsMalformed()
    {
        var declaration = Declared();

        ContentSourceRegistrationChecks.DeclarationValid(declaration with { Spec = declaration.Spec with { Name = " OLX" } })
            .Should().ContainSingle().Which.Should().Contain("'olx_uz_source'").And.Contain("'content-source-spec'").And.Contain("Name: ");
    }

    [Fact]
    public void DeclarationsValid_ShouldReportEveryBrokenDeclaration()
    {
        ContentSourceRegistrationChecks.DeclarationsValid([Declared(), Declared() with { RobotsPolicyType = RobotsPolicyType.Ignore }])
            .Should().ContainSingle();
    }

    private static ContentSourceRegistration Declared() => new()
    {
        Spec = ContentSourceSpecs.Web("olx.uz", ContentSourceReadMethod.Sitemap),
    };
}
