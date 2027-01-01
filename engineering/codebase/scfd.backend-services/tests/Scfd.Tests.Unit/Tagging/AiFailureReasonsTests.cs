using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Module.Budget;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace Scfd.Tests.Unit.Tagging;

/// <summary>An AI pass names why it has no answer in one camelCase text, whichever pass stores it.</summary>
public sealed class AiFailureReasonsTests
{
    [Fact]
    public void Text_ShouldWriteCamelCaseWithoutHyphens_ForEveryReason()
    {
        Enum.GetValues<AiFailureReasonType>().Select(AiFailureReasons.Text).Should()
            .OnlyContain(text => text.Length > 0 && char.IsLower(text[0]) && text.All(char.IsLetter))
            .And.OnlyHaveUniqueItems();
    }

    [Theory]
    [InlineData(nameof(AiFailureReasonType.SchemaInvalid), "schemaInvalid")]
    [InlineData(nameof(AiFailureReasonType.RateLimited), "rateLimited")]
    [InlineData(nameof(AiFailureReasonType.ProviderUnavailable), "providerUnavailable")]
    [InlineData(nameof(AiFailureReasonType.UseCaseIncompatible), "useCaseIncompatible")]
    [InlineData(nameof(AiFailureReasonType.AnswerInvalid), "answerInvalid")]
    public void Text_ShouldSpellTheReasonAsCamelCase(string reason, string expected)
    {
        AiFailureReasons.Text(Enum.Parse<AiFailureReasonType>(reason)).Should().Be(expected);
    }

    [Fact]
    public void Text_ShouldMatchTheBudgetGuardsReason_ForAnExhaustedBudget()
    {
        AiFailureReasons.Text(AiFailureReasonType.BudgetExhausted).Should().Be(ProcessingBudgetConstants.ExhaustedReason);
    }
}
