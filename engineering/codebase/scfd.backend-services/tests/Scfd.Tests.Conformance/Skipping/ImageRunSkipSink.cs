using Xunit.Abstractions;
using Xunit.Sdk;

namespace Scfd.Tests.Conformance.Skipping;

/// <summary>Turns an <see cref="ImageRunSkipException"/> failure into a skip, and passes other messages on.</summary>
public sealed class ImageRunSkipSink(IMessageSink inner) : LongLivedMarshalByRefObject, IMessageSink
{
    /// <inheritdoc />
    public bool OnMessage(IMessageSinkMessage message)
    {
        return inner.OnMessage(
            message is ITestFailed { ExceptionTypes: [var type, ..], Messages: [var reason, ..] } failed
                && type == typeof(ImageRunSkipException).FullName
                    ? new TestSkipped(failed.Test, reason)
                    : message);
    }
}
