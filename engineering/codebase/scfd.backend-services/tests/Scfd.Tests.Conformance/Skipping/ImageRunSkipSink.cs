using Xunit.Abstractions;
using Xunit.Sdk;

namespace Scfd.Tests.Conformance.Skipping;

/// <summary>Passes every execution message on, except a failure by <see cref="ImageRunSkipException"/>, which it passes on as a skip with the exception's reason.</summary>
public sealed class ImageRunSkipSink(IMessageSink inner) : LongLivedMarshalByRefObject, IMessageSink
{
    /// <inheritdoc />
    public bool OnMessage(IMessageSinkMessage message)
        => inner.OnMessage(message is ITestFailed { ExceptionTypes: [var type, ..], Messages: [var reason, ..] } failed
            && type == typeof(ImageRunSkipException).FullName
                ? new TestSkipped(failed.Test, reason)
                : message);
}
