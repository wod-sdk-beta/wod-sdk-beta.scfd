using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Scfd.Module.Budget;

namespace Scfd.Tests.Unit.Budget;

/// <summary>SCFD's wiring of the spend guard: its section, its registration and its refusal text.</summary>
/// <remarks>The guard's own tests are in <c>to-extract/ai/tests/Ai.Tests.Unit/Budgets</c>.</remarks>
public sealed class ProcessingBudgetTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 19, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Refusal_ShouldNameTheSpendTheLimitAndTheSettingToRaise()
    {
        var reading = new BudgetReading
        {
            Status = BudgetStatus.Hard, WindowStartUtc = Start, LimitMicroUsd = 10_000_000, SpentMicroUsd = 10_234_500, ReadAtUtc = Start,
        };

        reading.Refusal().Message.Should().Be("The AI spend limit for this window is reached (10.2345 of 10.0000 USD); "
            + "raise Scfd:Processing:Budget:LimitUsd or wait for the next window.");
        (reading with { HasReadFailed = true }).Refusal().Message.Should().Contain("could not be read");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1_000_000_001)]
    public void Options_ShouldRefuseALimitOutsideItsRange(decimal limit)
    {
        Failures(options => options.LimitUsd = limit).Should().ContainSingle().Which.Should().Contain("LimitUsd");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-0.1)]
    [InlineData(1.01)]
    public void Options_ShouldRefuseASoftShareOutsideZeroToOne(double share)
    {
        Failures(options => options.SoftShare = (decimal)share).Should().ContainSingle().Which.Should().Contain("SoftShare");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(29)]
    [InlineData(-1)]
    public void Options_ShouldRefuseACycleStartDayOutsideOneToTwentyEight(int day)
    {
        Failures(options => options.CycleStartDay = day).Should().ContainSingle().Which.Should().Contain("CycleStartDay");
    }

    [Theory]
    [InlineData("00:00:00")]
    [InlineData("-00:00:05")]
    [InlineData("01:00:01")]
    public void Options_ShouldRefuseARefreshIntervalOfNoTimeOrOverAnHour(string interval)
    {
        Failures(options => options.RefreshInterval = TimeSpan.Parse(interval)).Should().ContainSingle().Which.Should().Contain("RefreshInterval");
    }

    [Fact]
    public void Options_ShouldAcceptTheBoundsAndTheDefaults()
    {
        Failures(_ => { }).Should().BeEmpty();
        Failures(options => { options.LimitUsd = 200m; options.SoftShare = 1m; options.CycleStartDay = 28; options.RefreshInterval = TimeSpan.FromHours(1); })
            .Should().BeEmpty();
        Failures(options => options.SinceUtc = Start).Should().BeEmpty();
    }

    [Fact]
    public void Registration_ShouldAddTheRulesOnce_WhateverHowManyPassesRegisterTheGuard()
    {
        var services = new ServiceCollection();
        services.AddScfdProcessingBudget();
        services.AddScfdProcessingBudget();
        services.AddScfdProcessingBudget().Configure(options => options.CycleStartDay = 40);
        using var provider = services.BuildServiceProvider();

        FluentActions.Invoking(() => provider.GetRequiredService<IOptions<ProcessingBudgetOptions>>().Value)
            .Should().Throw<OptionsValidationException>().Which.Failures.Should().ContainSingle();
        services.Count(descriptor => descriptor.ServiceType == typeof(IProcessingBudget)).Should().Be(1);
    }

    private static IReadOnlyCollection<string> Failures(Action<ProcessingBudgetOptions> change)
    {
        var services = new ServiceCollection();
        services.AddScfdProcessingBudget().Configure(change);
        using var provider = services.BuildServiceProvider();

        try
        {
            _ = provider.GetRequiredService<IOptions<ProcessingBudgetOptions>>().Value;
            return [];
        }
        catch (OptionsValidationException invalid)
        {
            return [.. invalid.Failures];
        }
    }
}
