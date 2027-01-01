using System.Reflection;
using Scfd.Tests.Conformance.Skipping;
using Xunit.Abstractions;
using Xunit.Sdk;

[assembly: Xunit.TestFramework("Scfd.Tests.Conformance.Skipping.SkippingTestFramework", "Scfd.Tests.Conformance")]

namespace Scfd.Tests.Conformance.Skipping;

/// <summary>The conformance xunit framework: an <see cref="ImageRunSkipException"/> becomes a skip.</summary>
/// <remarks>xunit 2 cannot skip from inside a case, so the executor's sink turns that failure into a skip.</remarks>
public sealed class SkippingTestFramework(IMessageSink diagnosticMessageSink) : XunitTestFramework(diagnosticMessageSink)
{
    /// <inheritdoc />
    protected override ITestFrameworkExecutor CreateExecutor(AssemblyName assemblyName)
    {
        return new SkippingTestFrameworkExecutor(assemblyName, SourceInformationProvider, DiagnosticMessageSink);
    }
}
