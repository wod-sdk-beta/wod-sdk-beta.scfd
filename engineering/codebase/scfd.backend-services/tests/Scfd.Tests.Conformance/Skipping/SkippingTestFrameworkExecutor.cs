using System.Reflection;
using Xunit.Abstractions;
using Xunit.Sdk;

namespace Scfd.Tests.Conformance.Skipping;

/// <summary>Runs the cases with a sink that reports an <see cref="ImageRunSkipException"/> as a skip.</summary>
public sealed class SkippingTestFrameworkExecutor(
    AssemblyName assemblyName,
    ISourceInformationProvider sourceInformationProvider,
    IMessageSink diagnosticMessageSink) : XunitTestFrameworkExecutor(assemblyName, sourceInformationProvider, diagnosticMessageSink)
{
    /// <inheritdoc />
    protected override void RunTestCases(
        IEnumerable<IXunitTestCase> testCases,
        IMessageSink executionMessageSink,
        ITestFrameworkExecutionOptions executionOptions)
    {
        base.RunTestCases(testCases, new ImageRunSkipSink(executionMessageSink), executionOptions);
    }
}
