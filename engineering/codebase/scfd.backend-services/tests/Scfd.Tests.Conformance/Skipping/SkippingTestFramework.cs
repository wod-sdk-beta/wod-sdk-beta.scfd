using System.Reflection;
using Scfd.Tests.Conformance.Skipping;
using Xunit.Abstractions;
using Xunit.Sdk;

[assembly: Xunit.TestFramework("Scfd.Tests.Conformance.Skipping.SkippingTestFramework", "Scfd.Tests.Conformance")]

namespace Scfd.Tests.Conformance.Skipping;

/// <summary>The xunit framework of the conformance tier: it runs the cases as xunit does and reports an <see cref="ImageRunSkipException"/> as a skip.</summary>
/// <remarks>xunit 2 has no skip from inside a running case, so the executor's sink turns that one failure into a skip.</remarks>
public sealed class SkippingTestFramework(IMessageSink diagnosticMessageSink) : XunitTestFramework(diagnosticMessageSink)
{
    /// <inheritdoc />
    protected override ITestFrameworkExecutor CreateExecutor(AssemblyName assemblyName)
        => new SkippingTestFrameworkExecutor(assemblyName, SourceInformationProvider, DiagnosticMessageSink);
}
