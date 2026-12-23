namespace Scfd.Tests.Shared;

/// <summary>Captures what a host verb prints in a test.</summary>
public static class VerbOutput
{
    /// <summary>Runs a verb over captured streams and returns its exit code with both texts.</summary>
    /// <param name="run">Runs the verb with the output and the error stream it receives.</param>
    public static async Task<(int Exit, string Output, string Error)> CaptureAsync(Func<TextWriter, TextWriter, Task<int>> run)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        int exit = await run(output, error);

        return (exit, output.ToString(), error.ToString());
    }
}
