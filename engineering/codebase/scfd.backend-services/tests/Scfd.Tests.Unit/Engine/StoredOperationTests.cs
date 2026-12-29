using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Steps.Enums;

namespace Scfd.Tests.Unit.Engine;

/// <summary>Checks an attempt's operations document: the names it stores and the rows older than the key.</summary>
public sealed class StoredOperationTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 29, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Write_ShouldPutTheKeyAndTheArgumentsBesideTheMessage()
    {
        string json = StoredOperation.Write([new("claim", Start, Start.AddSeconds(1),
            new(StepOperationStatus.Failed, 2, 1, RunStepTexts.ClaimedOut.ToText([("count", 5)]), 503))]);

        json.Should().Be("""
            [{"key":"claim","startedAtUtc":"2026-12-29T08:00:00+00:00","finishedAtUtc":"2026-12-29T08:00:01+00:00","result":{"status":"failed","input":2,"output":1,"message":"The item was claimed 5 times without finishing; it is not claimed again.","httpStatus":503,"messageKey":"steps.claimed_out","messageArgs":{"count":5}}}]
            """);
    }

    [Fact]
    public void Read_ShouldReturnWhatWasWritten()
    {
        RunOperationModel[] operations =
        [
            new("open", Start), new("fetch", Start, Start.AddSeconds(1), new(Message: "fetched", HttpStatus: 200)),
            new("read", Start, Start.AddSeconds(2), new(StepOperationStatus.Failed, Message: RunStepTexts.LeaseExpired.ToText())),
        ];

        Read(StoredOperation.Write(operations)).Should().Equal(operations);
    }

    [Fact]
    public void Read_ShouldKeepTheMessage_WhenTheRowIsOlderThanTheKey()
    {
        var read = Read("""
            [{"key":"fetch","startedAtUtc":"2026-12-01T08:00:00+00:00","finishedAtUtc":"2026-12-01T08:00:01+00:00","result":{"status":"completed","input":null,"output":3,"message":"Worker lease expired.","httpStatus":200}}]
            """);

        read.Should().ContainSingle().Which.Result.Should().Be(new StepOperationResult(Output: 3, Message: new LocalizableText("Worker lease expired."), HttpStatus: 200));
    }

    private static RunOperationModel[] Read(string json) => StoredOperation.Read(StoreJson.Read<StoredOperation[]>(json, []));
}
