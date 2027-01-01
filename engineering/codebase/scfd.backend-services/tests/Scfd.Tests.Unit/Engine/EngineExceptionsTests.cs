using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;

namespace Scfd.Tests.Unit.Engine;

/// <summary>What an exception's trace says for the host log.</summary>
public sealed class EngineExceptionsTests
{
    private const string Text = "text of a private post";

    [Fact]
    public void TraceOf_ShouldGiveThePlacesAndTheTypesInside_WithoutAnyText()
    {
        string trace = EngineExceptions.TraceOf(Catch(() => ThrowOuter()));

        trace.Should().Contain(nameof(ThrowOuter)).And.Contain("---> FormatException").And.Contain(nameof(ThrowInner)).And.NotContain(Text);
    }

    [Fact]
    public void TraceOf_ShouldBeEmpty_WhenTheExceptionWasNeverThrown()
    {
        EngineExceptions.TraceOf(new InvalidOperationException(Text)).Should().BeEmpty();
    }

    private static void ThrowOuter()
    {
        try { ThrowInner(); }
        catch (FormatException error) { throw new InvalidOperationException(Text, error); }
    }

    private static void ThrowInner()
    {
        throw new FormatException(Text);
    }

    private static Exception Catch(Action action)
    {
        try { action(); }
        catch (Exception error) { return error; }

        throw new InvalidOperationException("Nothing was thrown.");
    }
}
