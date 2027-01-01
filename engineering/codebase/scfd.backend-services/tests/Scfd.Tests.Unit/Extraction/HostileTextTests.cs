using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace Scfd.Tests.Unit.Extraction;

/// <summary>Runs alone, since it measures the processor time of the whole process.</summary>
[CollectionDefinition(nameof(HostileTextTests), DisableParallelization = true)]
public sealed class HostileTextCollection;

/// <summary>Checks that no text makes a reader slow: the cost grows with the length and no faster.</summary>
[Collection(nameof(HostileTextTests))]
public sealed class HostileTextTests
{
    private const int LongText = 20_000;
    private const int Attempts = 6;
    private static readonly TimeSpan Unnoticed = TimeSpan.FromMilliseconds(25);
    private static readonly TimeSpan Slow = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan Hopeless = TimeSpan.FromSeconds(1);

    // An exponential pattern shows between 40 and 100 characters; the steps are small so that the test fails before it hangs.
    private static readonly int[] ShortTexts = [30, 45, 60, 80, 100, 130, 170, 220, 300];

    private static readonly string[] Units =
    [
        "1/", "1-", "1- ", "1 - ", "1-, ", "1–", "1 — ", "1−", "1,", "1, ", "1. ", "1:", "1 ", "1\u00a0", "1+", "1х", "1 & ", "1 и ", "1 va ", "1 до ", "1 to ",
        "1 dan ", "1 dan - ", "100 ", "100.", "100’", "1.1/", "1 млн ", "$1 ", "$1 000 ", "1% ", "1 м2 ", "№1 ", "2к$4", "998 ", "a.", "a@", "Навои 1, ", "дом 1, ",
        "dec 1, ", "2026 yil ", "1 месяц ", "от 1 ", "депозит ", "коммунальные отдельно ", "kommunal narx ", "lekin ", "depozitga ", "обязательно ", "комиссия 1% ", " ", "\t", "\n",
        "1" + new string(' ', 299), "a" + new string('\n', 99), "o'", "a’b‘", "va ", "и ", "ў", "a" + new string('\'', 99),
    ];

    private static readonly Dictionary<string, Action<string>> Readers = new()
    {
        ["prices"] = text => ExtractionRules.Prices(text),
        ["dates"] = text => ExtractionRules.Dates(text),
        ["contacts"] = text => ExtractionRules.Contacts(text, uzbekContentSource: true),
        ["language"] = text => ExtractionRules.Language(text, null),
        ["phones"] = text => PhoneScrub.Apply(text),
        ["stated amount"] = text => RentalTermEvidence.HasStatedAmount(text, 7m),
        ["stated date"] = text => RentalTermEvidence.HasStatedDate(text, "2026-12-05", DatePrecisionLevel.Day),
        ["area rate"] = text => PostExtractionValidation.RateIn(text, 7m, null),
        ["deposit"] = text => Check(text, "депозит ", quote => RentalTermsAnswer.Empty with { Deposit = Term(quote, new RentalDeposit(7, "USD", null)) }),
        ["minimum stay"] = text => Check(text, "минимум ", quote => RentalTermsAnswer.Empty with { MinimumStay = Term(quote, new RentalDuration(7, RentalDurationUnitType.Month)) }),
        ["advance"] = text => Check(text, "предоплата ", quote => RentalTermsAnswer.Empty with { AdvanceRent = Term(quote, new RentalAdvance(null, null, 7, null)) }),
        ["utilities"] = text => Check(text, "коммунальные ", quote => RentalTermsAnswer.Empty with { Utilities = Term(quote, new RentalUtilities(RentalUtilitiesBillingType.Included)) }),
        ["commission"] = CheckCommission,
    };

    /// <summary>Gets the name of each reader of post or quote text.</summary>
    public static TheoryData<string> ReaderNames => [.. Readers.Keys];

    [Theory]
    [MemberData(nameof(ReaderNames))]
    public void Read_ShouldTakeTimeInProportionToTheText_WhateverItHolds(string reader)
    {
        Action<string> read = Readers[reader];

        foreach (string unit in Units)
        {
            foreach (int length in ShortTexts)
            {
                IsQuick(read, Repeat(unit, length)).Should().BeTrue("{0} characters of '{1}' must not stop {2}", length, unit, reader);
                IsQuick(read, Repeat(unit, length) + "100:1 декабря").Should().BeTrue("{0} characters of '{1}' before a date must not stop {2}", length, unit, reader);
            }

            IsProportional(read, unit).Should().BeTrue("{0} characters of '{1}' must cost {2} about twice what half of them do", LongText, unit, reader);
        }
    }

    private static bool IsQuick(Action<string> read, string text)
    {
        for (int attempt = 0; attempt < Attempts; attempt++)
        {
            TimeSpan cost = CostOf(read, text);

            if (cost <= Slow)
                return true;
            if (cost > Hopeless)
                return false;
        }

        return false;
    }

    /// <summary>Whether twice the text costs about twice the time; a busy machine slows both halves of a pair alike.</summary>
    private static bool IsProportional(Action<string> read, string unit)
    {
        string half = Repeat(unit, LongText / 2) + "100:1 декабря", full = Repeat(unit, LongText) + "100:1 декабря";
        for (int attempt = 0; attempt < Attempts; attempt++)
        {
            TimeSpan cost = CostOf(read, full);

            if (cost > Hopeless)
                return false;
            if (cost <= Unnoticed || cost <= 3 * CostOf(read, half))
                return true;
        }

        return false;
    }

    // Processor time, unlike a clock, does not count the time other processes take.
    private static TimeSpan CostOf(Action<string> read, string text)
    {
        TimeSpan start = Environment.CpuUsage.TotalTime;
        read(text);
        return Environment.CpuUsage.TotalTime - start;
    }

    private static string Repeat(string unit, int length)
    {
        return string.Concat(Enumerable.Repeat(unit, (length / unit.Length) + 1))[..length];
    }

    private static RentalTerm<T> Term<T>(string quote, T value) where T : class
    {
        return new(RentalTermStatus.Present, [new(quote, value)]);
    }

    private static void Check(
        string text,
        string cue,
        Func<string, RentalTermsAnswer> answer)
    {
        RentalTermEvidence.CheckTerms(answer(cue + text), cue + text, cue.Length + text.Length);
    }

    private static void CheckCommission(string text)
    {
        string quote = "комиссия " + text;
        var answer = new ListingRentalTerms(None<ListingDeposit>(), None<ListingAdvance>(), None<ListingUtilities>(), None<ListingDuration>(),
            Term(quote, new ListingCommission(null, null, 7, null)));
        RentalTermEvidence.CheckListingTerms(answer, quote, quote.Length);
    }

    private static RentalTerm<T> None<T>() where T : class
    {
        return new(RentalTermStatus.Unknown, []);
    }
}
