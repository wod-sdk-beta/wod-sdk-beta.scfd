using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Sources.Collection;
using WoW.Two.Sdk.Beta.Be.Sources.Fetching;

namespace Sources.Tests.Unit.Collection;

public sealed class SourceCollectionErrorsTests
{
    [Theory]
    [InlineData(FetchOutcome.Gone, AppErrorType.NotFound, "gone")]
    [InlineData(FetchOutcome.RobotsDisallowed, AppErrorType.Forbidden, "robots_disallowed")]
    [InlineData(FetchOutcome.Restricted, AppErrorType.Forbidden, "restricted")]
    [InlineData(FetchOutcome.NotApproved, AppErrorType.Forbidden, "not_approved")]
    [InlineData(FetchOutcome.Challenge, AppErrorType.ExternalUnavailable, "challenge")]
    [InlineData(FetchOutcome.WaitingRoom, AppErrorType.ExternalUnavailable, "waiting_room")]
    [InlineData(FetchOutcome.Blocked, AppErrorType.ExternalUnavailable, "blocked")]
    [InlineData(FetchOutcome.RateLimited, AppErrorType.ExternalUnavailable, "rate_limited")]
    [InlineData(FetchOutcome.LoginRequired, AppErrorType.ExternalUnavailable, "login_required")]
    [InlineData(FetchOutcome.RenderRequired, AppErrorType.ExternalUnavailable, "render_required")]
    [InlineData(FetchOutcome.CapabilityUnavailable, AppErrorType.ExternalUnavailable, "render_required")]
    [InlineData(FetchOutcome.Unrecognized, AppErrorType.ExternalUnavailable, "unrecognized")]
    [InlineData(FetchOutcome.DecodeError, AppErrorType.ExternalUnavailable, "decode_error")]
    [InlineData(FetchOutcome.FetchTimeout, AppErrorType.ExternalUnavailable, "fetch_timeout")]
    public void FromOutcome_ShouldMapTheOutcomeTable(FetchOutcome outcome, AppErrorType type, string code)
    {
        var error = SourceCollectionErrors.FromOutcome(outcome, TimeSpan.FromMinutes(1));

        error.Type.Should().Be(type);
        SourceCollectionErrors.Code(error).Should().Be(code);
        SourceCollectionErrors.Outcome(error).Should().Be(outcome);
    }

    [Theory]
    [InlineData(FetchOutcome.RateLimited, true)]
    [InlineData(FetchOutcome.Challenge, true)]
    [InlineData(FetchOutcome.HttpError, false)]
    public void FromOutcome_ShouldCarryTheWaitOfARefusalOnly(FetchOutcome outcome, bool carried)
    {
        var wait = SourceCollectionErrors.RetryAfter(SourceCollectionErrors.FromOutcome(outcome, TimeSpan.FromMinutes(3)));

        wait.Should().Be(carried ? TimeSpan.FromMinutes(3) : null);
    }

    [Fact]
    public void FromOutcome_ShouldRejectOk()
    {
        FluentActions.Invoking(() => SourceCollectionErrors.FromOutcome(FetchOutcome.Ok)).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void InvalidRequest_ShouldBeAValidationErrorWithoutAnOutcome()
    {
        var error = SourceCollectionErrors.InvalidRequest("Both.");

        error.Type.Should().Be(AppErrorType.Validation);
        SourceCollectionErrors.Code(error).Should().Be(SourceCollectionErrors.InvalidRequestCode);
        SourceCollectionErrors.Outcome(error).Should().BeNull();
    }
}
