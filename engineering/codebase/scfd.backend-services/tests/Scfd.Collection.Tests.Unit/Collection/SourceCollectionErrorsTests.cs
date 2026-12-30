using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

namespace Scfd.Collection.Tests.Unit.Collection;

public sealed class SourceCollectionErrorsTests
{
    [Theory]
    [InlineData(FetchOutcomeType.Gone, AppErrorType.NotFound, "gone")]
    [InlineData(FetchOutcomeType.RobotsDisallowed, AppErrorType.Forbidden, "robots_disallowed")]
    [InlineData(FetchOutcomeType.Restricted, AppErrorType.Forbidden, "restricted")]
    [InlineData(FetchOutcomeType.NotApproved, AppErrorType.Forbidden, "not_approved")]
    [InlineData(FetchOutcomeType.Challenge, AppErrorType.ExternalUnavailable, "challenge")]
    [InlineData(FetchOutcomeType.WaitingRoom, AppErrorType.ExternalUnavailable, "waiting_room")]
    [InlineData(FetchOutcomeType.Blocked, AppErrorType.ExternalUnavailable, "blocked")]
    [InlineData(FetchOutcomeType.RateLimited, AppErrorType.ExternalUnavailable, "rate_limited")]
    [InlineData(FetchOutcomeType.LoginRequired, AppErrorType.ExternalUnavailable, "login_required")]
    [InlineData(FetchOutcomeType.RenderRequired, AppErrorType.ExternalUnavailable, "render_required")]
    [InlineData(FetchOutcomeType.CapabilityUnavailable, AppErrorType.ExternalUnavailable, "render_required")]
    [InlineData(FetchOutcomeType.Unrecognized, AppErrorType.ExternalUnavailable, "unrecognized")]
    [InlineData(FetchOutcomeType.DecodeError, AppErrorType.ExternalUnavailable, "decode_error")]
    [InlineData(FetchOutcomeType.FetchTimeout, AppErrorType.ExternalUnavailable, "fetch_timeout")]
    public void FromOutcome_ShouldMapTheOutcomeTable(
        FetchOutcomeType outcome,
        AppErrorType type,
        string code)
    {
        var error = SourceCollectionErrors.FromOutcome(outcome, TimeSpan.FromMinutes(1));

        error.Type.Should().Be(type);
        SourceCollectionErrors.Code(error).Should().Be(code);
        SourceCollectionErrors.Outcome(error).Should().Be(outcome);
    }

    [Theory]
    [InlineData(FetchOutcomeType.RateLimited, true)]
    [InlineData(FetchOutcomeType.Challenge, true)]
    [InlineData(FetchOutcomeType.FetchTimeout, true)]
    [InlineData(FetchOutcomeType.HttpError, false)]
    public void FromOutcome_ShouldCarryTheWaitOfARefusalAndOfAPageNotAskedFor(FetchOutcomeType outcome, bool carried)
    {
        var wait = SourceCollectionErrors.RetryAfter(SourceCollectionErrors.FromOutcome(outcome, TimeSpan.FromMinutes(3)));

        wait.Should().Be(carried ? TimeSpan.FromMinutes(3) : null);
    }

    [Fact]
    public void FromOutcome_ShouldRejectOk()
    {
        FluentActions.Invoking(() => SourceCollectionErrors.FromOutcome(FetchOutcomeType.Ok)).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(FetchOutcomeType.FetchTimeout, true)]
    [InlineData(FetchOutcomeType.HttpError, false)]
    public void FromFailure_ShouldKeepTheFailure_AndItsWaitOnlyForAnOutcomeThatHasOne(FetchOutcomeType outcome, bool hasWait)
    {
        var failure = new SourceFailure { OutcomeType = outcome, RetryAfter = TimeSpan.FromMinutes(3), IsDeferred = hasWait };

        var error = SourceCollectionErrors.FromFailure(failure, "Stopped.");

        SourceCollectionErrors.Failure(error).Should().Be(hasWait ? failure : failure with { RetryAfter = null });
        error.Message.Should().Be("Stopped.");
    }

    [Fact]
    public void FromOutcome_ShouldPutOneTypedFailureIntoTheMetadata()
    {
        var evidence = new SourceFailureEvidence { HttpStatus = 403, FinalUrl = TestRegistry.Ad("1"), Message = "Stopped." };

        var error = SourceCollectionErrors.FromOutcome(FetchOutcomeType.Challenge, challenge: ChallengeType.CaptchaTurnstile, evidence: evidence);

        error.Metadata!.Keys.Should().BeEquivalentTo(SourceCollectionErrors.CodeKey, SourceCollectionErrors.FailureKey);
        SourceCollectionErrors.Failure(error).Should().Be(new SourceFailure
        {
            OutcomeType = FetchOutcomeType.Challenge, ChallengeType = ChallengeType.CaptchaTurnstile, Evidence = evidence,
        });
    }

    [Fact]
    public void InvalidRequest_ShouldBeAValidationErrorWithoutAFailure()
    {
        var error = SourceCollectionErrors.InvalidRequest("Both.");

        error.Type.Should().Be(AppErrorType.Validation);
        SourceCollectionErrors.Code(error).Should().Be(SourceCollectionErrors.InvalidRequestCode);
        SourceCollectionErrors.Failure(error).Should().BeNull();
        SourceCollectionErrors.Outcome(error).Should().BeNull();
    }
}
