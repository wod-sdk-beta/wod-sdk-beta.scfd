using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Budget;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace Scfd.Tests.Unit.Tagging;

/// <summary>An AI pass names why it has no answer in one camelCase text, whichever pass stores it.</summary>
public sealed class AiFailureReasonsTests
{
    [Fact]
    public void Text_ShouldWriteCamelCaseWithoutHyphens_ForEveryReason() =>
        Enum.GetValues<AiFailureReason>().Select(AiFailureReasons.Text).Should()
            .OnlyContain(text => text.Length > 0 && char.IsLower(text[0]) && text.All(char.IsLetter))
            .And.OnlyHaveUniqueItems();

    [Theory]
    [InlineData(nameof(AiFailureReason.SchemaInvalid), "schemaInvalid")]
    [InlineData(nameof(AiFailureReason.RateLimited), "rateLimited")]
    [InlineData(nameof(AiFailureReason.ProviderUnavailable), "providerUnavailable")]
    [InlineData(nameof(AiFailureReason.UseCaseIncompatible), "useCaseIncompatible")]
    [InlineData(nameof(AiFailureReason.AnswerInvalid), "answerInvalid")]
    public void Text_ShouldSpellTheReasonAsCamelCase(string reason, string expected) =>
        AiFailureReasons.Text(Enum.Parse<AiFailureReason>(reason)).Should().Be(expected);

    [Fact]
    public void Text_ShouldMatchTheBudgetGuardsReason_ForAnExhaustedBudget() =>
        AiFailureReasons.Text(AiFailureReason.BudgetExhausted).Should().Be(ProcessingBudgetConstants.ExhaustedReason);
}
