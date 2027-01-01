using AwesomeAssertions;
using Scfd.Tests.Unit.ContentPackages;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Tests.Unit.Registration;

/// <summary>The rules the reader bindings pass before a start writes anything.</summary>
public sealed class SourceReaderRulesTests
{
    private const string Market = "market_website";
    private const string Poster = "poster_website";

    private static readonly ContentPackageDeclaration Package = SyncSamples.Package([SyncSamples.Publisher("market")],
        [SyncSamples.Source(Market, "market"), SyncSamples.Source(Poster, "market", "https://poster.example/")]);

    [Fact]
    public void Validate_ShouldPass_WhenEverySourceHasOneReaderOrNone()
    {
        SourceReaderBinding[] bindings = [Bound(new("market"), Market), new(new Reader("shared"), ContentSourceReadMethod.Feed)];

        Validate(bindings, new Step("market", "detail"), new Step("market", "check"), new Step("shared", "detail")).Should().BeNull();
    }

    [Fact]
    public void Validate_ShouldRefuse_WhenTwoReadersAreBoundToOneSource()
    {
        Refusal([Bound(new("market"), Market), Bound(new("second"), Market)]).Should().Be((Market, "DuplicateReader",
            $"Content source {Market}: the readers market and second are bound to it. Bind one, which serves every operation."));
    }

    [Fact]
    public void Validate_ShouldRefuse_WhenTwoSharedReadersCanReadOneSource()
    {
        SourceReaderBinding[] bindings =
            [Bound(new("poster"), Poster), new(new Reader("one"), ContentSourceReadMethod.Page), new(new Reader("two"), ContentSourceReadMethod.Page)];

        Refusal(bindings).Should().Be((Market, "DuplicateReader",
            $"Content source {Market}: the readers one and two are bound to it. Bind one, which serves every operation."));
    }

    [Fact]
    public void Validate_ShouldRefuse_WhenNoPackageDeclaresTheBoundSource()
    {
        Refusal([Bound(new("market"), "market_websit")]).Should().Be(("market_websit", "ForeignReader",
            "Content source market_websit: the reader market is bound to it, and no loaded package declares it."));
    }

    [Fact]
    public void Validate_ShouldRefuse_WhenTheBoundReaderCannotReadTheSource()
    {
        Refusal([Bound(new("poster", "poster.example"), Market)]).Should().Be((Market, "UnreadableSource",
            $"Content source {Market}: the reader poster is bound to it and cannot read https://market.example/."));
    }

    [Fact]
    public void Validate_ShouldRefuse_WhenTwoBrokersRunOneStepOfTheReader()
    {
        Refusal([Bound(new("market"), Market)], new Step("market", "detail"), new Step("other", "detail"), new Step("market", "detail"))
            .Should().Be((Market, "DuplicateStep", $"Content source {Market}: 2 brokers run the step detail of its reader market. Register one."));
    }

    [Fact]
    public void Validate_ShouldGiveTheSameFailure_WhenTheRegistrationsAreReversed()
    {
        SourceReaderBinding[] bindings =
            [Bound(new("second"), Poster), Bound(new("market"), Market), Bound(new("first"), Poster), Bound(new("poster", "poster.example"), Market)];
        Step[] steps = [new("market", "detail"), new("first", "check"), new("first", "check"), new("market", "detail")];

        var forward = Validate(bindings, steps)!;
        var reversed = Validate([.. bindings.Reverse()], [.. steps.Reverse()])!;

        forward.ContentSourceKey!.Value.Value.Should().Be(Market);
        Errors(forward).Select(error => error.Code).Should().BeEquivalentTo("DuplicateReader", "DuplicateReader", "UnreadableSource", "DuplicateStep", "DuplicateStep");
        reversed.ContentSourceKey.Should().Be(forward.ContentSourceKey);
        Errors(reversed).Should().Equal(Errors(forward));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Of_ShouldTakeTheReaderThatNamesTheSource_WhenASharedOneCanReadItToo(bool isReversed)
    {
        SourceReaderBinding[] bindings = [Bound(new("market"), Market), new(new Reader("shared"), ContentSourceReadMethod.Page)];
        var readers = new SourceReaders(isReversed ? bindings.Reverse() : bindings);

        readers.Of(Source(Market))!.Key.Should().Be("market");
        readers.Of(Source(Poster))!.Key.Should().Be("shared", "no binding names it");
        readers.Of(Source(Poster) with { ReadMethod = ContentSourceReadMethod.Feed }).Should().BeNull("the shared reader is bound to pages alone");
    }

    [Fact]
    public void Of_ShouldGiveNoReader_WhenTheSourceHasTwoOrItsOwnCannotReadIt()
    {
        var readers = new SourceReaders([Bound(new("one"), Market), Bound(new("two"), Market), Bound(new("market", "market.example"), Poster),
            new(new Reader("shared"), ContentSourceReadMethod.Page)]);

        readers.Of(Source(Market)).Should().BeNull();
        readers.Of(Source(Poster)).Should().BeNull("a shared reader does not stand in for the bound one");
    }

    private static SourceReaderBinding Bound(Reader reader, string contentSourceKey)
    {
        return new(reader, new ContentSourceKey(contentSourceKey));
    }

    private static ContentSourceModel Source(string key)
    {
        return SourceReaderRules.ModelOf(Package.ContentSources.Single(source => source.Key.Value == key));
    }

    private static ContentPackageSyncError? Validate(SourceReaderBinding[] bindings, params Step[] steps)
    {
        return SourceReaderRules.Validate(new SourceReaders(bindings), steps, [Package]);
    }

    private static (string Source, string Code, string Message) Refusal(SourceReaderBinding[] bindings, params Step[] steps)
    {
        var failure = Validate(bindings, steps)!;
        failure.StageType.Should().Be(ContentPackageSyncStageType.Composition);
        var error = Errors(failure).Should().ContainSingle().Subject;

        return (failure.ContentSourceKey!.Value.Value, error.Code, error.Message);
    }

    private static FieldError[] Errors(ContentPackageSyncError failure)
    {
        return [.. ((ValidationError)failure.Cause!).Failures];
    }

    /// <summary>A reader of one host's sources, or of every source when it names no host.</summary>
    private sealed class Reader(string key, string? host = null) : ISourceAdapter
    {
        public string Key => key;

        public bool CanServe(ContentSourceModel source)
        {
            return host is null || source.Url?.IdnHost == host;
        }

        public AdapterDescriptor Describe(ContentSourceModel source)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class Step(string adapterKey, string stepKey) : IStepBroker
    {
        public string AdapterKey => adapterKey;

        public string StepKey => stepKey;

        public Task<StepResult> ExecuteAsync(
            StepItem item,
            IStepContext context,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }
    }
}
